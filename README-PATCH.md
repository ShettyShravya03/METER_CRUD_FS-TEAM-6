# MDMS Phase 2 focused patch

This is a **focused patch**, not a replacement repository. It wires the Profile & Settings
Security (change password) and Notifications (save email/SMS preferences) forms to the
existing authenticated Backend endpoints.

## Apply
1. Stop the Frontend (`Ctrl+C` in its terminal).
2. Back up the current repository or create a Git commit/stash.
3. Copy the `Frontend` folder from this ZIP into the root of your existing repository.
   Allow the four files to be overwritten.
4. Do not overwrite `appsettings*.json`, migrations, the database, or the Backend.
5. Start the Backend and Frontend again.
6. Sign in as each role and open Profile & Settings > Security.
7. Try a wrong current password (must show an error); then a correct current password
   with a policy-compliant new password (must succeed).
8. Sign in again using the new password.
9. Open Notifications, change Email/SMS preferences, save, refresh the page and verify
   the saved values remain.

## Important
- The patch uses the existing API endpoints `PUT /api/profile/password` and
  `PUT /api/profile/notifications`; it does not introduce new database tables or migrations.
- JWT remains in the server-side session; browser JavaScript calls only same-origin MVC routes.
- Profile personal-details saving is intentionally not changed in this patch.
- Forgot-password and account-setup email delivery still depends on valid SMTP settings
  supplied through environment variables/user-secrets. Never commit SMTP credentials.
- This patch has not been run against your live Neon database or your local Windows runtime.
  Test on a branch and inspect the browser Network tab and Backend logs before merging.
