using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BitFab.KW1281Test;
using BitFab.KW1281Test.Blocks;
using BitFab.KW1281Test.Interface;
using BitFab.KW1281Test.Logging;
using Kw1281Mobile.Usb;

namespace Kw1281Mobile;

public sealed record LiveReading(int Group, IReadOnlyList<SensorValue>? Values);

/// <summary>
/// Runs Greg's commands on a thread of their own, one at a time, and collects everything they print.
/// </summary>
public sealed class DiagnosticRunner
{
    /// <summary>Called on the worker thread before it starts, so the phone can raise its priority.</summary>
    public static Action? PrepareThread { get; set; }

    private readonly Func<IInterface> _open;
    private volatile bool _stop;
    private long _stoppedAt;
    private volatile bool _live;
    private int _busy;

    public DiagnosticRunner(Func<IInterface> open) => _open = open;

    public bool IsBusy => _busy != 0;

    /// <summary>Raised on the worker thread for every line the tool writes.</summary>
    public event Action<ToolLine>? LineWritten;

    /// <summary>The measuring group shown by <see cref="ReadLive"/>. May change while it runs.</summary>
    public int LiveGroup { get; set; } = 1;

    /// <summary>Ends the running command. Live values finish the reading they are on first.</summary>
    public void Stop()
    {
        _stoppedAt = Environment.TickCount64;
        _stop = true;
    }

    // Live values say goodbye to the module properly, so they get a moment before the cut-off.
    private bool CutOff => _stop && (!_live || Environment.TickCount64 - _stoppedAt > 3000);

    /// <summary>Identifies one module and reads its fault memory.</summary>
    public Task<ModuleReport> ReadModule(int address) => Run(cable => Read(cable, address, quick: false));

    /// <summary>Reads several modules in a row. Modules that stay silent are skipped quickly.</summary>
    public Task<List<ModuleReport>> ReadModules(IReadOnlyList<int> addresses, Action<int>? starting, Action<ModuleReport>? finished) =>
        Run(cable =>
        {
            var reports = new List<ModuleReport>();
            foreach (var address in addresses)
            {
                if (_stop)
                {
                    break;
                }
                starting?.Invoke(address);
                var report = Read(cable, address, quick: true);
                reports.Add(report);
                finished?.Invoke(report);
            }
            return reports;
        });

    /// <summary>Clears the fault memory of one module, then reads it again.</summary>
    public Task<ModuleReport> ClearFaults(int address, int faultsBefore) => Run(cable =>
    {
        var report = Read(cable, address, quick: false, clear: true);
        report.FaultsBeforeClearing = faultsBefore;
        return report;
    });

    /// <summary>Reads <see cref="LiveGroup"/> over and over until stopped.</summary>
    public Task<ModuleReport> ReadLive(int address, Action<LiveReading> reading) => Run(cable =>
    {
        var report = new ModuleReport { Address = address, Status = ModuleStatus.Incomplete };
        Collect(cable, report, () =>
        {
            var tester = new Tester(cable, address);
            var session = tester.WakeUpAny(isStopRequested: () => _stop);
            _live = true;
            while (!_stop)
            {
                var group = LiveGroup;
                var values = tester.GroupReadManyAny(session, [(byte)group])[0].Values;
                reading(new LiveReading(group, values));
            }
            tester.EndCommunication();
        });
        return report;
    });

    private ModuleReport Read(GuardedCable cable, int address, bool quick, bool clear = false)
    {
        var report = new ModuleReport { Address = address, Status = ModuleStatus.Incomplete };
        cable.HeardAnything = false;
        Collect(cable, report, () =>
        {
            var tester = new Tester(cable, address);
            // In a full scan, a module that says nothing at all is not asked three times.
            var session = tester.WakeUpAny(
                evenParityWakeup: quick ? false : null,
                isStopRequested: () => _stop || (quick && !cable.HeardAnything));
            report.IsKwp2000 = session.IsKwp2000;
            if (session.IsKwp2000)
            {
                try
                {
                    tester.ReadIdentAny(session);
                }
                catch (Exception ex) when (ex is not StoppedException and not CableUnpluggedException)
                {
                    Log.WriteLine(ex.Message); // Some modules refuse this. Their faults may still be readable.
                }
            }
            if (clear)
            {
                tester.ClearFaultCodesAny(session);
            }
            tester.ReadFaultCodesAny(session);
            tester.EndCommunication();
        });

        OutputParser.Apply(report, report.Lines.Select(l => l.Text));
        if (report.Status == ModuleStatus.Incomplete)
        {
            report.Status = _stop ? ModuleStatus.Stopped
                : cable.HeardAnything ? ModuleStatus.Incomplete
                : ModuleStatus.NoAnswer;
        }
        return report;
    }

    private void Collect(GuardedCable cable, ModuleReport report, Action work)
    {
        Program.Log = new LineLog(text =>
        {
            var line = new ToolLine(DateTime.Now, text);
            report.Lines.Add(line);
            LineWritten?.Invoke(line);
        });
        try
        {
            work();
        }
        catch (CableUnpluggedException)
        {
            throw;
        }
        catch (Exception ex) when (ex is UnableToProceedException or StoppedException or OperationCanceledException)
        {
            // Greg's code has already written down why, or the user pressed Stop.
        }
        catch (Exception ex)
        {
            report.Problem = ex.Message;
            Log.WriteLine(ex.Message);
        }
        // Greg's wakeup retries swallow exceptions, so look at the cable itself as well.
        if (cable.Unplugged)
        {
            throw new CableUnpluggedException();
        }
    }

    private Task<T> Run<T>(Func<GuardedCable, T> work)
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0)
        {
            throw new InvalidOperationException("Another command is still running.");
        }
        _stop = false;
        _live = false;
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                PrepareThread?.Invoke();
                T result;
                using (var cable = new GuardedCable(_open(), () => CutOff))
                {
                    // Greg's OpenPort does the same: many cables power their transceiver from DTR.
                    cable.SetDtr(false);
                    Thread.Sleep(300);
                    cable.SetDtr(true);
                    Thread.Sleep(300);
                    result = work(cable);
                }
                Interlocked.Exchange(ref _busy, 0);
                done.SetResult(result);
            }
            catch (Exception ex)
            {
                Interlocked.Exchange(ref _busy, 0);
                done.SetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = "KW1281",
            Priority = ThreadPriority.Highest
        };
        thread.Start();
        return done.Task;
    }

    private sealed class StoppedException() : Exception("Stopped.");

    /// <summary>Puts the partial writes of Greg's log together into whole lines.</summary>
    private sealed class LineLog(Action<string> write) : ILog
    {
        private readonly StringBuilder _line = new();

        public void Write(string message, LogDest dest)
        {
            if (dest != LogDest.File)
            {
                _line.Append(message);
            }
        }

        public void WriteLine(LogDest dest) => WriteLine("", dest);

        public void WriteLine(string message, LogDest dest)
        {
            if (dest == LogDest.File)
            {
                return;
            }
            _line.Append(message);
            var text = _line.ToString().TrimEnd();
            _line.Clear();
            if (text.Length > 0)
            {
                write(text);
            }
        }

        public void Close() { }
        public void Dispose() { }
    }

    /// <summary>Lets a Stop interrupt a running command, and notes whether the car said anything.</summary>
    private sealed class GuardedCable(IInterface inner, Func<bool> stopped) : IInterface
    {
        public bool HeardAnything { get; set; }
        public bool Unplugged { get; private set; }

        private T Guard<T>(Func<T> call)
        {
            try
            {
                return call();
            }
            catch (CableUnpluggedException)
            {
                Unplugged = true;
                throw;
            }
        }

        private void Guard(Action call) => Guard(() => { call(); return 0; });

        public byte ReadByte()
        {
            // Wait in short steps so that Stop does not have to sit out an 8 second timeout.
            var total = inner.ReadTimeout;
            try
            {
                for (var waited = 0; ; waited += 250)
                {
                    if (stopped())
                    {
                        throw new StoppedException();
                    }
                    inner.ReadTimeout = Math.Min(250, Math.Max(1, total - waited));
                    try
                    {
                        var b = Guard(inner.ReadByte);
                        HeardAnything |= !_echoExpected;
                        _echoExpected = false;
                        return b;
                    }
                    catch (TimeoutException) when (waited + 250 < total)
                    {
                    }
                }
            }
            finally
            {
                inner.ReadTimeout = total;
            }
        }

        // The cable hears its own bytes. Those do not count as an answer.
        private bool _echoExpected;

        public void WriteByteRaw(byte b)
        {
            _echoExpected = true;
            Guard(() => inner.WriteByteRaw(b));
        }

        public void WriteBytesRaw(byte[] bytes) => Guard(() => inner.WriteBytesRaw(bytes));
        public void SetBreak(bool on) => Guard(() => inner.SetBreak(on));
        public void ClearReceiveBuffer() => Guard(inner.ClearReceiveBuffer);
        public void SetBaudRate(int baudRate) => Guard(() => inner.SetBaudRate(baudRate));
        public void SetParity(Parity parity) => Guard(() => inner.SetParity(parity));
        public void SetDtr(bool on) => Guard(() => inner.SetDtr(on));
        public void SetRts(bool on) => Guard(() => inner.SetRts(on));
        public int ReadTimeout { get => inner.ReadTimeout; set => inner.ReadTimeout = value; }
        public int WriteTimeout { get => inner.WriteTimeout; set => inner.WriteTimeout = value; }
        public void Dispose() => inner.Dispose();
    }
}
