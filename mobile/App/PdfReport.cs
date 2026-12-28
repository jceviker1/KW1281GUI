using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Kw1281Mobile.Explain;
using SkiaSharp;

namespace Kw1281Mobile.App;

/// <summary>The full report as a PDF: everything the app knows about the parts it has read.</summary>
internal static class PdfReport
{
    public static void Write(Stream output, IReadOnlyList<ModuleReport> modules, bool demo, Language language)
    {
        // The first run only counts the pages, for "page 1 of 4".
        var pages = new Writer(Stream.Null, modules, demo, language, null).Run();
        new Writer(output, modules, demo, language, pages).Run();
    }

    private sealed class Writer(
        Stream output, IReadOnlyList<ModuleReport> modules, bool demo, Language language, int? totalPages)
    {
        // A4 in points
        private const float PageWidth = 595, PageHeight = 842, Left = 48, Right = PageWidth - 48, Top = 48, Bottom = PageHeight - 60;

        private static readonly SKColor Ink = new(0x14, 0x20, 0x2B), Muted = new(0x55, 0x65, 0x73), Line = new(0xD5, 0xDC, 0xE2),
            Accent = new(0x0B, 0x5C, 0x8A), Good = new(0x1B, 0x7A, 0x43), Warn = new(0x9A, 0x5B, 0x00), Bad = new(0xB3, 0x26, 0x1E);

        private readonly SKTypeface _regular = SKTypeface.FromFamilyName(null, SKFontStyle.Normal);
        private readonly SKTypeface _bold = SKTypeface.FromFamilyName(null, SKFontStyle.Bold);
        private readonly CultureInfo _culture = CultureInfo.GetCultureInfo(language == Language.German ? "de-DE" : "en-GB");
        private SKDocument _document = null!;
        private SKCanvas _canvas = null!;
        private int _page;
        private float _y;

        private string T(Text text) => text.In(language);

        public int Run()
        {
            using var document = SKDocument.CreatePdf(output, new SKDocumentPdfMetadata { Title = T(Strings.FullReport), Creator = T(Strings.AppName) });
            _document = document;
            NewPage();
            Front();
            foreach (var module in modules.Where(m => m.Status != ModuleStatus.NoAnswer || modules.Count == 1))
            {
                Module(module);
            }
            Protocols();
            EndPage();
            document.Close();
            return _page;
        }

        // ------------------------------------------------------------ Content

        private void Front()
        {
            var single = modules.Count == 1;
            Write(single ? T(Modules.Get(modules[0].Address).Name) : T(Strings.FullReport), 24, Ink, true);
            _y += 4;
            var read = modules.SelectMany(m => m.Lines).Select(l => l.Time).DefaultIfEmpty(DateTime.Now).Min();
            Write($"{T(Strings.ReadOn)} {read.ToString("f", _culture)}", 11, Muted);
            if (demo)
            {
                Write($"{T(Strings.DemoOn)}: {T(Strings.DemoOnHelp)}", 11, Warn, true);
            }
            _y += 8;
            if (modules.Select(m => m.Vin).FirstOrDefault(v => v != null) is { } vin)
            {
                Fact(Strings.Vin, vin);
            }
            if (single)
            {
                return;
            }

            var answered = modules.Where(m => m.Status != ModuleStatus.NoAnswer).ToList();
            var faults = answered.Sum(m => m.Faults.Count);
            var incomplete = answered.Count(m => m.Status is ModuleStatus.Incomplete or ModuleStatus.Stopped);
            _y += 8;
            Write(answered.Count == 0 ? T(Strings.NothingAnswered)
                : T(Strings.Summary(faults, answered.Count(m => m.Faults.Count > 0))), 16, Ink, true);
            Write(T(Strings.SummaryDetail(answered.Count(m => m.Status == ModuleStatus.NoFaults), incomplete)), 11, Ink);
            _y += 8;
            foreach (var module in answered)
            {
                Need(18);
                _canvas.DrawCircle(Left + 4, _y + 8, 4, Paint(Color(module)));
                Draw(T(Modules.Get(module.Address).Name), Left + 16, _y + 12, 11, Ink, true);
                Draw(T(Report.StatusText(module)), Left + 210, _y + 12, 11, Ink);
                _y += 18;
            }
            var silent = modules.Where(m => m.Status == ModuleStatus.NoAnswer).Select(m => T(Modules.Get(m.Address).Name)).ToList();
            if (silent.Count > 0)
            {
                _y += 6;
                Write($"{T(Strings.NotFound)} {string.Join(", ", silent)}.", 10, Muted);
            }
        }

        private void Module(ModuleReport module)
        {
            // Keep the heading together with the first lines below it.
            Need(130);
            Rule();
            Write($"{T(Modules.Get(module.Address).Name)} ({module.Address:X2})", 16, Ink, true);
            Write(T(Modules.Get(module.Address).Purpose), 10, Muted);
            _y += 4;
            Write(T(Report.StatusText(module)), 12, Color(module), true);
            if (Report.StatusHelp(module) is { } help)
            {
                Write(T(help), 10.5f, Ink);
            }
            if (module.FaultsBeforeClearing is { } before)
            {
                Write(T(Strings.BeforeClearing(before)), 10.5f, Ink);
            }
            _y += 6;
            foreach (var (name, value) in Report.Facts(module))
            {
                Fact(name, value);
            }
            foreach (var fault in module.Faults)
            {
                Fault(FaultCatalog.Explain(fault, module.IsKwp2000, language));
            }
        }

        private void Fault(ExplainedFault fault)
        {
            Need(90);
            _y += 10;
            Write($"{fault.CodeText}  {fault.Title}", 13, fault.Safety ? Bad : Ink, true, 12);
            Write(string.Join(". ", new[] { fault.Safety ? T(Strings.Safety) : null, fault.When, fault.Detail }.Where(x => x != null)) + ".",
                10.5f, fault.Intermittent ? Muted : Warn, true, 12);
            _y += 2;
            Write($"{T(Strings.WhatItMeans)}: {fault.Meaning}", 10.5f, Ink, false, 12);
            Write($"{T(Strings.WhatToDo)}: {fault.NextStep}", 10.5f, Ink, false, 12);
            Write($"Original: {fault.Raw}", 9, Muted, false, 12);
        }

        private void Protocols()
        {
            Need(130);
            Rule();
            Write(T(Strings.OriginalHelp), 16, Ink, true);
            Write(T(Strings.OriginalNote), 10, Muted);
            foreach (var module in modules.Where(m => m.Lines.Count > 0))
            {
                Need(40);
                _y += 8;
                Write($"{T(Modules.Get(module.Address).Name)} ({module.Address:X2})", 11, Ink, true);
                foreach (var line in module.Lines.Where(l => !string.IsNullOrWhiteSpace(l.Text)))
                {
                    Write($"{line.Time:HH:mm:ss}  {line.Text.Trim()}", 8.5f, Ink);
                }
            }
        }

        private void Fact(Text name, string value)
        {
            Need(16);
            Draw(T(name), Left, _y + 11, 10.5f, Muted);
            var indent = 170f;
            Write(value, 10.5f, Ink, false, indent);
        }

        private static SKColor Color(ModuleReport module) => module.Status switch
        {
            ModuleStatus.NoFaults => Good,
            ModuleStatus.NoAnswer => Muted,
            _ => Warn
        };

        // ------------------------------------------------------------ Drawing

        private void NewPage()
        {
            _canvas = _document.BeginPage(PageWidth, PageHeight);
            _page++;
            _y = Top;
        }

        private void EndPage()
        {
            var number = totalPages is { } total ? $"{_page} / {total}" : $"{_page}";
            Draw($"{T(Strings.AppName)} {Updater.Current}. {T(Strings.ReportFooter)}", Left, PageHeight - 34, 8, Muted);
            using var font = new SKFont(_regular, 8);
            Draw(number, Right - font.MeasureText(number), PageHeight - 34, 8, Muted);
            _document.EndPage();
        }

        private void Rule()
        {
            if (_y > Top)
            {
                _y += 14;
                _canvas.DrawLine(Left, _y, Right, _y, Paint(Line));
                _y += 12;
            }
        }

        private void Need(float height)
        {
            if (_y + height > Bottom)
            {
                EndPage();
                NewPage();
            }
        }

        private static SKPaint Paint(SKColor color) => new() { Color = color, IsAntialias = true, StrokeWidth = 0.8f };

        private void Draw(string text, float x, float y, float size, SKColor color, bool bold = false)
        {
            using var font = new SKFont(bold ? _bold : _regular, size);
            using var paint = Paint(color);
            _canvas.DrawText(text, x, y, font, paint);
        }

        /// <summary>Writes a paragraph, wrapped to the page.</summary>
        private void Write(string text, float size, SKColor color, bool bold = false, float indent = 0)
        {
            using var font = new SKFont(bold ? _bold : _regular, size);
            foreach (var line in Wrap(Printable(text), font, Right - Left - indent))
            {
                Need(size * 1.4f);
                _y += size * 1.05f;
                Draw(line, Left + indent, _y, size, color, bold);
                _y += size * 0.35f;
            }
        }

        // Modules sometimes send control characters in their names.
        private static string Printable(string text) =>
            string.Concat(text.Select(c => char.IsControl(c) ? ' ' : c));

        private static IEnumerable<string> Wrap(string text, SKFont font, float width)
        {
            var line = new StringBuilder();
            foreach (var word in text.Split(' '))
            {
                var rest = word;
                if (line.Length > 0 && font.MeasureText($"{line} {rest}") > width)
                {
                    yield return line.ToString();
                    line.Clear();
                }
                // A word longer than the line, such as a long hex dump, is cut.
                while (font.MeasureText(rest) > width && rest.Length > 1)
                {
                    var fits = Math.Max(1, font.BreakText(rest, width));
                    yield return rest[..fits];
                    rest = rest[fits..];
                }
                if (line.Length > 0)
                {
                    line.Append(' ');
                }
                line.Append(rest);
            }
            yield return line.ToString();
        }
    }
}
