# Pinpoint

Pin windows, adjust opacity and restore saved window positions.

## Download

[![Download Pinpoint for Windows x64](download.svg)](https://github.com/Yung1sclan/Pinpoint/releases/latest/download/Pinpoint.exe)

Download `Pinpoint.exe` and run it on Windows 10 (2004 or later) or Windows 11 x64. .NET is included. The executable is unsigned.

[Release notes and SHA-256](https://github.com/Yung1sclan/Pinpoint/releases/latest)

## Build and run

To reproduce the portable build, run `./publish.ps1` with the .NET 8 SDK in PowerShell 7. The result is `bin/Pinpoint.exe`.

Use Windows 10 (2004 or newer) or Windows 11, the .NET 8 SDK and PowerShell 7. Run `./build.ps1` from the repository root.

Open `Apps\Pinpoint\Pinpoint.exe`. Keep the files in its folder together. To add desktop and Start menu shortcuts run `./install.ps1`. Run `./install.ps1 -Remove` before moving the folder.

## Using Pinpoint

Keep Pinpoint open and press **Ctrl + Alt + P** while the target window is active, or use Choose window. Toggle Always on top, Borderless and Click-through, or drag the opacity slider. **Ctrl + Alt + U resets all window styles**, including click-through. Click-through stays manual and is disabled if the reset shortcut is taken. Elevated windows and apps that draw their own frames or manage their own transparency can restrict these controls.

Save a position while the window is in its normal state. Restore brings it back to the saved monitor or fits it on an available display. Enable automatic styling to apply the current appearance and saved position to new windows of that executable. Update saves changes. Saved apps lets you forget rules. Closing Pinpoint normally restores styles and leaves positions where you placed them.

## Testing

Run `./test.ps1` after building. Generated test files stay under Tests.

[All apps](https://github.com/Yung1sclan/Apps) · [HK Grotesk license](HKGrotesk-OFL.txt) · [Inter license](Inter-LICENSE.txt)
