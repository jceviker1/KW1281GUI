# License texts of the parts these apps include

Every build must ship the texts of what it contains. The builds pick them up from here by
folder, so adding a file is enough. The file name is the title shown in the apps.

| Folder | Shipped with |
| --- | --- |
| `shared` | desktop and Android app |
| `desktop` | Windows, Linux and ChromeOS app |
| `android` | Android app |
| `chromebook` | Chromebook installers, for the copy of KW1281Test in them |

KW1281Test's own license is `LICENSE-KW1281Test.txt` in the main folder. The one for the USB
cable drivers is next to them in `mobile/Engine/Usb`.

The texts are copied unchanged from each project's repository or package. Only the headings in
`AppImage runtime` and the first paragraph of `AndroidX and Kotlin` were added. When a package is
added, or one moves to a new major version, check whether its text changed.
