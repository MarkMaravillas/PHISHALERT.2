using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PHISHALERT
{
    /// <summary>
    /// Service for secure storage of Google OAuth tokens using Windows Data Protection API (DPAPI)
    /// </summary>
    public static class TokenStorageService
    {
        private static readonly string TokenFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PhishAlert",
            "tokens.dat"
        );

        static TokenStorageService()
        {
            // Ensure directory exists
            var directory = Path.GetDirectoryName(TokenFilePath);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        /// <summary>
        /// Securely store the refresh token using Windows DPAPI
        /// </summary>
        public static void StoreRefreshToken(string refreshToken)
        {
            try
            {
                if (string.IsNullOrEmpty(refreshToken))
                {
                    ClearStoredToken();
                    return;
                }

                // Convert token to bytes
                byte[] tokenBytes = Encoding.UTF8.GetBytes(refreshToken);

                // Encrypt using DPAPI (CurrentUser scope - only this user can decrypt)
                byte[] encryptedBytes = ProtectedData.Protect(
                    tokenBytes,
                    null,
                    DataProtectionScope.CurrentUser
                );

                // Write to file
                File.WriteAllBytes(TokenFilePath, encryptedBytes);
            }
            catch (Exception ex)
            {
                throw new Exception("Failed to store refresh token securely", ex);
            }
        }

        /// <summary>
        /// Retrieve and decrypt the stored refresh token
        /// </summary>
        public static string GetStoredRefreshToken()
        {
            try
            {
                if (!File.Exists(TokenFilePath))
                {
                    return null;
                }

                // Read encrypted bytes
                byte[] encryptedBytes = File.ReadAllBytes(TokenFilePath);

                // Decrypt using DPAPI
                byte[] decryptedBytes = ProtectedData.Unprotect(
                    encryptedBytes,
                    null,
                    DataProtectionScope.CurrentUser
                );

                // Convert back to string
                return Encoding.UTF8.GetString(decryptedBytes);
            }
            catch
            {
                // If decryption fails, the file might be corrupted or from a different user
                // Clear it and return null
                ClearStoredToken();
                return null;
            }
        }

        /// <summary>
        /// Clear the stored refresh token (for logout)
        /// </summary>
        public static void ClearStoredToken()
        {
            try
            {
                if (File.Exists(TokenFilePath))
                {
                    File.Delete(TokenFilePath);
                }
            }
            catch
            {
                // Log but don't throw - this is cleanup code
                System.Diagnostics.Debug.WriteLine("Failed to clear token");
            }
        }

        /// <summary>
        /// Check if a refresh token is stored
        /// </summary>
        public static bool HasStoredToken()
        {
            return File.Exists(TokenFilePath);
        }
    }
}
