# Safe migration from Kombos per-user (4.9.3 or older) to 5.0.0

Older versions installed in `%LocalAppData%\Programs\Kombos`. Current versions install in `%ProgramFiles%\Kombos` with administrator approval.

1. Exit the old Kombos from its tray menu (not merely minimize).
2. Under the original user account open Windows Settings → Apps → Installed apps (or Apps & features), uninstall the old Kombos and **keep settings and conversations**. Do not select deletion of app data. Do not delete the AppData folder.
3. Run the new official setup. Select Start with Windows again if desired.
4. Launch Kombos and verify the settings and conversations.

The elevated setup intentionally refuses a detected legacy per-user installation (Inno exit 7). It must never invoke an uninstaller or recursively delete files from a user-writable directory with elevated privileges, even if a registry entry points there. Do not bypass this safeguard. An orphaned installation should be resolved through normal Windows repair/uninstall under the original user.

Run 52082790672 confirmed this refusal, as well as native R7 playback, reduced motion, fresh install, repair and uninstall. The updated disposable test now verifies unchanged legacy program/registration/startup/settings/private data on refusal, then separately uninstalls the pinned official legacy fixture, re-runs setup, selects startup explicitly, and verifies preserved bytes. This is not a claim of automatic migration or a standard-user UAC test. Exact new run pending.
