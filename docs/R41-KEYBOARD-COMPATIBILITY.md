# R4.1 keyboard compatibility

Global Ctrl+Alt+K and Ctrl+Alt+Space registrations and WM_HOTKEY dispatch are disabled in the Windows/Microsoft 365 compatibility build. The HWND hook for window sizing remains installed; tray Open and Kombos Anywhere continue to use existing actions. Suppress misleading conflict balloons for intentionally disabled chords. No new global shortcut, no release, no tests/builds executed; remaining help/translation text and runtime acceptance need review.
