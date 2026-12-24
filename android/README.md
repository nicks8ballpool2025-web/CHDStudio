# CHD Studio Mobile (Android)

This is the first native Android application scaffold.

## Current status

The starter app launches, lets the user select multiple files through Android's Storage Access Framework, and displays the selected document names. **It does not yet convert, verify, extract, inspect, or batch-process disc images.** Those features require porting and validating the existing .NET processing libraries and replacing desktop-specific Avalonia services with Android-compatible storage and background-work implementations.

## Build

Open this directory in Android Studio, or run `gradle assembleDebug`.

The debug APK is written to `app/build/outputs/apk/debug/app-debug.apk`.

Minimum Android version: Android 8.0 (API 26). Target SDK: 35.
