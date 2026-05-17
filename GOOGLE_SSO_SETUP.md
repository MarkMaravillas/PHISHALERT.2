# Google SSO Setup Guide for PhishAlert

This guide will walk you through setting up Google Cloud Console to enable Google Single Sign-On (SSO) for the PhishAlert application.

## Prerequisites
- A Google account (Gmail or Google Workspace account)
- Access to [Google Cloud Console](https://console.cloud.google.com/)

## Step 1: Create Google Cloud Project

1. Go to [Google Cloud Console](https://console.cloud.google.com/)
2. Click the project selector dropdown at the top
3. Click "New Project"
4. Enter a project name (e.g., "PhishAuth")
5. Click "Create"
6. Wait for the project to be created (may take a minute)

## Step 2: Enable Google+ API

1. In the Google Cloud Console, ensure your new project is selected
2. Navigate to **APIs & Services** → **Library**
3. Search for "Google+ API" or "Google Identity"
4. Click on it and click "Enable"

## Step 3: Configure OAuth 2.0 Consent Screen

1. Go to **APIs & Services** → **OAuth consent screen**
2. Choose **External** (for public apps) and click "Create"
3. Fill in the required fields:
   - **App name**: PhishAlert
   - **User support email**: Your email address
   - **Developer contact information**: Your email address
4. Click "Save and Continue"
5. **Scopes** step:
   - Click "Add or Remove Scopes"
   - Search for and add:
     - `openid` - Required for OpenID Connect
     - `email` - To get user's email address
     - `profile` - To get user's name and profile picture
   - Click "Update" then "Save and Continue"
6. **Test users** step: You can skip this for now (click "Save and Continue")
7. **Summary** step: Review and click "Back to Dashboard"

## Step 4: Create OAuth 2.0 Credentials

1. Go to **APIs & Services** → **Credentials**
2. Click **Create Credentials** → **OAuth client ID**
3. Application type: **Desktop app**
4. Name: **PhishAlert Desktop**
5. Click **Create**
6. A dialog will appear with your **Client ID** and **Client Secret**
7. **Important**: Copy both values and save them securely

**Note**: The application uses a local HTTP server callback (`http://127.0.0.1:8080/callback`) which is the modern, recommended approach for desktop applications. After you authorize the app, Google will automatically redirect to your local server, and the application will capture the authorization code without requiring manual copy-paste.

## Step 5: Configure PhishAlert Application

1. Open the PhishAlert project in Visual Studio
2. Navigate to `PHISHALERT\App.config`
3. Replace the placeholder values:
   ```xml
   <add key="GoogleClientId" value="YOUR_GOOGLE_CLIENT_ID_HERE" />
   <add key="GoogleClientSecret" value="YOUR_GOOGLE_CLIENT_SECRET_HERE" />
   ```
   with your actual credentials from Google Cloud Console:
   ```xml
   <add key="GoogleClientId" value="123456789-abcdefghijklmnop.apps.googleusercontent.com" />
   <add key="GoogleClientSecret" value="GOCSPX-xxxxxxxxxxxxxxxxxxxxxxxx" />
   ```
4. Save the file

## Step 6: Build and Run

1. Build the PhishAlert solution in Visual Studio
2. Run the application
3. You should now see "Sign in with Google" and "Sign up with Google" buttons on the login and sign-up pages

## How It Works

### First-Time Login
1. User clicks "Sign in with Google"
2. Browser opens to Google's OAuth consent screen
3. User authorizes PhishAlert to access their Google account
4. Google redirects back with an authorization code
5. Application exchanges the code for access and refresh tokens
6. User's Google account information is retrieved
7. If the email matches an existing account, it links to that account
8. If no matching email exists, a new account is created
9. Refresh token is securely stored using Windows Data Protection API
10. User is logged in and redirected to the dashboard

### Subsequent Logins
1. On application startup, the app checks for a stored refresh token
2. If found, it silently refreshes the access token
3. User is automatically logged in without re-authentication
4. If token refresh fails, user is prompted to authenticate again

### Logout
1. When user logs out, the stored refresh token is cleared
2. Next login will require re-authentication

## Security Notes

- **Never commit App.config with real credentials** to version control
- The refresh token is stored encrypted using Windows Data Protection API (DPAPI)
- Only the current Windows user can decrypt the token
- Tokens are stored in `%LOCALAPPDATA%\PhishAlert\tokens.dat`
- The token is machine-specific and user-specific

## Troubleshooting

### "Google authentication failed" error
- Verify that Client ID and Client Secret are correctly configured in App.config
- Ensure the OAuth consent screen is properly configured
- Check that the required scopes (openid, email, profile) are enabled
- Ensure port 8080 is not blocked by firewall or in use by another application

### "Failed to start local HTTP listener" error
- This occurs if port 8080 is already in use by another application
- Close any application using port 8080, or modify the port in GoogleAuthService.cs
- Ensure Windows Firewall allows the application to listen on port 8080

### "Redirect URI mismatch" error
- Ensure you selected "Desktop app" as the application type in Google Cloud Console
- The redirect URI should be automatically handled by the local HTTP server
- If manually configuring, use: `http://127.0.0.1:8080/callback`

### Token refresh fails on startup
- This is normal if the refresh token has expired or been revoked
- The app will fall back to showing the login page
- User can re-authenticate to get a new refresh token

### Application won't build
- Ensure you have restored NuGet packages:
  - Right-click the solution in Visual Studio
  - Select "Restore NuGet Packages"
  - Or run: `nuget restore PHISHALERT.sln`

## Additional Resources

- [Google OAuth 2.0 Documentation](https://developers.google.com/identity/protocols/oauth2)
- [Google Cloud Console](https://console.cloud.google.com/)
- [Google.Apis.Auth Documentation](https://developers.google.com/api-client-library/dotnet/guide/aaa_oauth)
