using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Configuration;

namespace PHISHALERT
{
    /// <summary>
    /// Helper class for secure credential storage using Windows Credential Manager API.
    /// This provides a secure way to store and retrieve sensitive credentials without hardcoding them.
    /// </summary>
    public static class CredentialVault
    {
        #region P/Invoke Declarations

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredRead(string targetName, CredentialType type, int flags, out Credential credential);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredWrite(ref Credential credential, uint flags);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredDelete(string targetName, CredentialType type, int flags);

        #endregion

        #region Structures and Enums

        private enum CredentialType
        {
            Generic = 1
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Credential
        {
            public int Flags;
            public CredentialType Type;
            public string TargetName;
            public string Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public int CredentialBlobSize;
            public IntPtr CredentialBlob;
            public int Persist;
            public int AttributeCount;
            public IntPtr Attributes;
            public string TargetAlias;
            public string UserName;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Stores a credential securely in Windows Credential Manager.
        /// </summary>
        /// <param name="targetName">Unique identifier for the credential (e.g., "PhishAlert_GmailApp")</param>
        /// <param name="userName">Username associated with the credential</param>
        /// <param name="password">Password to store securely</param>
        /// <param name="comment">Optional comment describing the credential</param>
        /// <returns>True if successful, false otherwise</returns>
        public static bool StoreCredential(string targetName, string userName, string password, string comment = null)
        {
            if (string.IsNullOrEmpty(targetName) || string.IsNullOrEmpty(password))
            {
                return false;
            }

            try
            {
                byte[] passwordBytes = Encoding.Unicode.GetBytes(password);
                IntPtr passwordPtr = Marshal.AllocCoTaskMem(passwordBytes.Length);
                Marshal.Copy(passwordBytes, 0, passwordPtr, passwordBytes.Length);

                var credential = new Credential
                {
                    Flags = 0,
                    Type = CredentialType.Generic,
                    TargetName = targetName,
                    Comment = comment ?? string.Empty,
                    LastWritten = new System.Runtime.InteropServices.ComTypes.FILETIME(),
                    CredentialBlobSize = passwordBytes.Length,
                    CredentialBlob = passwordPtr,
                    Persist = 2, // CRED_PERSIST_LOCAL_MACHINE
                    AttributeCount = 0,
                    Attributes = IntPtr.Zero,
                    TargetAlias = null,
                    UserName = userName ?? string.Empty
                };

                bool success = CredWrite(ref credential, 0);
                Marshal.FreeCoTaskMem(passwordPtr);

                if (!success)
                {
                    int error = Marshal.GetLastWin32Error();
                    throw new System.ComponentModel.Win32Exception(error);
                }

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to store credential: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Retrieves a credential from Windows Credential Manager.
        /// </summary>
        /// <param name="targetName">Unique identifier for the credential</param>
        /// <param name="password">Output parameter containing the password if found</param>
        /// <param name="userName">Output parameter containing the username if found</param>
        /// <returns>True if credential was found and retrieved, false otherwise</returns>
        public static bool GetCredential(string targetName, out string password, out string userName)
        {
            password = null;
            userName = null;

            if (string.IsNullOrEmpty(targetName))
            {
                return false;
            }

            try
            {
                Credential credential;
                bool success = CredRead(targetName, CredentialType.Generic, 0, out credential);

                if (!success)
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error != 1168) // ERROR_NOT_FOUND
                    {
                        System.Diagnostics.Debug.WriteLine($"Failed to read credential: {error}");
                    }
                    return false;
                }

                if (credential.CredentialBlobSize > 0 && credential.CredentialBlob != IntPtr.Zero)
                {
                    byte[] passwordBytes = new byte[credential.CredentialBlobSize];
                    Marshal.Copy(credential.CredentialBlob, passwordBytes, 0, credential.CredentialBlobSize);
                    password = Encoding.Unicode.GetString(passwordBytes);
                }

                userName = credential.UserName;
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to retrieve credential: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Deletes a credential from Windows Credential Manager.
        /// </summary>
        /// <param name="targetName">Unique identifier for the credential</param>
        /// <returns>True if successful, false otherwise</returns>
        public static bool DeleteCredential(string targetName)
        {
            if (string.IsNullOrEmpty(targetName))
            {
                return false;
            }

            try
            {
                bool success = CredDelete(targetName, CredentialType.Generic, 0);

                if (!success)
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error != 1168) // ERROR_NOT_FOUND
                    {
                        System.Diagnostics.Debug.WriteLine($"Failed to delete credential: {error}");
                    }
                }

                return success;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to delete credential: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Checks if a credential exists in Windows Credential Manager.
        /// </summary>
        /// <param name="targetName">Unique identifier for the credential</param>
        /// <returns>True if credential exists, false otherwise</returns>
        public static bool CredentialExists(string targetName)
        {
            string password, userName;
            return GetCredential(targetName, out password, out userName);
        }

        #endregion

        #region Application-Specific Methods

        /// <summary>
        /// Gets the Gmail app password for OTP email sending.
        /// Target: PhishAlert_GmailApp
        /// </summary>
        public static bool GetGmailCredentials(out string email, out string appPassword)
        {
            email = null;
            appPassword = null;

            // First try Windows Credential Manager
            if (GetCredential("PhishAlert_GmailApp", out appPassword, out email))
            {
                if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(appPassword))
                {
                    return true;
                }
                // If values were empty, fall through to config fallback
            }

            // Fallback: try App.config keys (not recommended for production, but useful when Credential Manager isn't available)
            try
            {
                string cfgEmail = ConfigurationManager.AppSettings["GmailSenderEmail"];
                string cfgPassword = ConfigurationManager.AppSettings["GmailAppPassword"];

                if (!string.IsNullOrWhiteSpace(cfgEmail) && !string.IsNullOrWhiteSpace(cfgPassword))
                {
                    email = cfgEmail;
                    appPassword = cfgPassword;
                    return true;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error reading Gmail credentials from config: {ex.Message}");
            }

            return false;
        }

        /// <summary>
        /// Stores the Gmail app password for OTP email sending.
        /// Target: PhishAlert_GmailApp
        /// </summary>
        public static bool StoreGmailCredentials(string email, string appPassword)
        {
            return StoreCredential("PhishAlert_GmailApp", email, appPassword, "PhishAlert Gmail App Password for OTP");
        }

        /// <summary>
        /// Gets the Google OAuth client secret.
        /// Target: PhishAlert_GoogleOAuth
        /// </summary>
        public static bool GetGoogleOAuthCredentials(out string clientId, out string clientSecret)
        {
            clientId = null;
            clientSecret = null;
            return GetCredential("PhishAlert_GoogleOAuth", out clientSecret, out clientId);
        }

        /// <summary>
        /// Stores the Google OAuth credentials.
        /// Target: PhishAlert_GoogleOAuth
        /// </summary>
        public static bool StoreGoogleOAuthCredentials(string clientId, string clientSecret)
        {
            return StoreCredential("PhishAlert_GoogleOAuth", clientId, clientSecret, "PhishAlert Google OAuth Credentials");
        }

        #endregion
    }
}
