# R4.1 keyboard compatibility

Global Ctrl+Alt+K and Ctrl+Alt+Space registrations and WM_HOTKEY dispatch are disabled in the Windows/Microsoft 365 compatibility build. The HWND hook for window sizing remains installed; tray Open and Kombos Anywhere continue to use existing actions. Suppress misleading conflict balloons for intentionally disabled chords. No new global shortcut, no release, no tests/builds executed; remaining help/translation text and runtime acceptance need review.

## 2026-12-19 closure
Live Anywhere hints in EL/EN/FR/DE now describe the notification-area launch, not the disabled global chord. Historical changelog entries retained as history. Anywhere uses a bounded scrollable popup; command palette shows visible/total matches, wraps long labels, and only double-clicking a selected actual list item executes. Modified Enter is not a submit/execute shortcut. Native WPF CI and physical DPI/focus review remain required.
