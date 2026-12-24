# CHD Studio Mobile — .NET Android port

This Android target uses CHDSharp directly so CHD decoding runs in managed code on the device. The current first milestone converts the first supported data track from a single-track-first CD CHD into a 2048-byte-sector ISO. Audio tracks are intentionally omitted from ISO output. This is an early port; multi-track export, CUE/BIN input in this C# host, verification, batch operations, and broader desktop features remain to be ported and tested.

Build in GitHub Actions with the Android debug APK workflow. The project targets .NET 11 for Android and Android API 26+.
