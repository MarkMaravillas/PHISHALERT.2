using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Google.Apis.Auth;
using Microsoft.Data.SqlClient;

namespace PHISHALERT
{
    /// <summary>
    /// Service for handling Google OAuth 2.0 authentication
    /// </summary>
    public static class GoogleAuthService
    {
        private static string ClientId
        {
            get
            {
                // Try to get from Credential Manager first
                string clientId, clientSecret;
                if (CredentialVault.GetGoogleOAuthCredentials(out clientId, out clientSecret))
                {
                    if (!string.IsNullOrEmpty(clientId))
                    {
                        return clientId;
                    }
                }
                // Fallback to App.config (for backward compatibility during migration)
                string configClientId = System.Configuration.ConfigurationManager.AppSettings["GoogleClientId"];
                if (!string.IsNullOrEmpty(configClientId))
                {
                    return configClientId;
                }
                throw new Exception("Google Client ID is not configured. Please add it to App.config or Windows Credential Manager.");
            }
        }

        private static string ClientSecret
        {
            get
            {
                // Try to get from Credential Manager first
                string clientId, clientSecret;
                if (CredentialVault.GetGoogleOAuthCredentials(out clientId, out clientSecret))
                {
                    if (!string.IsNullOrEmpty(clientSecret))
                    {
                        return clientSecret;
                    }
                }
                // Fallback to App.config (for backward compatibility during migration)
                string configClientSecret = System.Configuration.ConfigurationManager.AppSettings["GoogleClientSecret"];
                if (!string.IsNullOrEmpty(configClientSecret))
                {
                    return configClientSecret;
                }
                throw new Exception("Google Client Secret is not configured. Please add it to App.config or Windows Credential Manager.");
            }
        }
        private static string[] Scopes = new[] { "openid", "email", "profile" };
        private static readonly string RedirectUri = "http://127.0.0.1:8080/callback";
        private static readonly HttpClient httpClient = new HttpClient();
        private static HttpListener httpListener;
        private static string receivedAuthorizationCode;

        /// <summary>
        /// User information returned from Google authentication
        /// </summary>
        public class GoogleUserInfo
        {
            public string Email { get; set; }
            public string GoogleId { get; set; }
            public string FullName { get; set; }
            public string ProfilePictureUrl { get; set; }
            public string RefreshToken { get; set; }
        }

        /// <summary>
        /// Authenticate with Google using OAuth 2.0 flow
        /// </summary>
        public static async Task<GoogleUserInfo> AuthenticateAsync()
        {
            try
            {
                SecurityAuditLogger.LogCredentialAccess("GoogleOAuth", true);

                // Build authorization URL manually
                string authUrl = $"https://accounts.google.com/o/oauth2/v2/auth?client_id={ClientId}&redirect_uri={Uri.EscapeDataString(RedirectUri)}&scope={Uri.EscapeDataString(string.Join(" ", Scopes))}&response_type=code&access_type=offline";

                // Start local HTTP listener to capture callback
                receivedAuthorizationCode = null;
                StartLocalHttpListener();

                // Open browser for user authentication
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = authUrl,
                    UseShellExecute = true
                });

                // Wait for authorization code from callback
                var code = await WaitForAuthorizationCodeAsync();

                // Stop the HTTP listener
                StopLocalHttpListener();

                if (string.IsNullOrWhiteSpace(code))
                {
                    SecurityAuditLogger.LogSecurityError("Google OAuth", "Authorization code not provided");
                    throw new Exception("Authorization code was not provided.");
                }

                // Exchange authorization code for tokens using HTTP
                var tokenResponse = await ExchangeCodeForTokenAsync(code);

                // Get user info from ID token
                var payload = await GoogleJsonWebSignature.ValidateAsync(tokenResponse.id_token);

                var userInfo = new GoogleUserInfo
                {
                    Email = payload.Email,
                    GoogleId = payload.Subject,
                    FullName = payload.Name,
                    ProfilePictureUrl = payload.Picture,
                    RefreshToken = tokenResponse.refresh_token
                };

                return userInfo;
            }
            catch (Exception ex)
            {
                SecurityAuditLogger.LogSecurityError("Google OAuth Failed", ex.Message);
                throw new Exception("Google authentication failed", ex);
            }
        }

        /// <summary>
        /// Exchange authorization code for tokens
        /// </summary>
        private static async Task<TokenResponse> ExchangeCodeForTokenAsync(string code)
        {
            var tokenRequest = new Dictionary<string, string>
            {
                { "client_id", ClientId },
                { "client_secret", ClientSecret },
                { "code", code },
                { "redirect_uri", RedirectUri },
                { "grant_type", "authorization_code" }
            };

            var response = await httpClient.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(tokenRequest));
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<TokenResponse>(content);
        }

        /// <summary>
        /// Refresh the access token using the stored refresh token
        /// </summary>
        public static async Task<string> RefreshAccessTokenAsync(string refreshToken)
        {
            try
            {
                var tokenRequest = new Dictionary<string, string>
                {
                    { "client_id", ClientId },
                    { "client_secret", ClientSecret },
                    { "refresh_token", refreshToken },
                    { "grant_type", "refresh_token" }
                };

                var response = await httpClient.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(tokenRequest));
                response.EnsureSuccessStatusCode();

                var content = await response.Content.ReadAsStringAsync();
                var tokenResponse = JsonSerializer.Deserialize<TokenResponse>(content);
                return tokenResponse.access_token;
            }
            catch (Exception ex)
            {
                throw new Exception("Failed to refresh access token", ex);
            }
        }

        /// <summary>
        /// Token response from Google
        /// </summary>
        private class TokenResponse
        {
            public string access_token { get; set; }
            public string refresh_token { get; set; }
            public string id_token { get; set; }
            public string token_type { get; set; }
            public int expires_in { get; set; }
        }

        /// <summary>
        /// Handle Google authentication - links to existing account or creates new one
        /// </summary>
        public static int HandleGoogleAuthentication(GoogleUserInfo userInfo)
        {
            string connectionString = @"Server=(localdb)\MSSQLLocalDB;Database=PhishAlertDB;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=False;";

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();

                // Check if user exists by email
                string selectQuery = "SELECT UserId, Username, GoogleId FROM Users WHERE Email = @email";

                using (SqlCommand selectCommand = new SqlCommand(selectQuery, connection))
                {
                    selectCommand.Parameters.AddWithValue("@email", userInfo.Email);

                    using (SqlDataReader reader = selectCommand.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            // User exists - link Google account
                            int userId = reader.GetInt32(0);
                            string existingUsername = reader.GetString(1);
                            object existingGoogleId = reader["GoogleId"];

                            reader.Close();

                            // If not already linked to Google, update with Google info
                            if (existingGoogleId == DBNull.Value || string.IsNullOrEmpty(existingGoogleId.ToString()))
                            {
                                string updateQuery = @"
                                    UPDATE Users 
                                    SET GoogleId = @googleId, 
                                        FullName = @fullName, 
                                        ProfilePictureUrl = @profilePictureUrl,
                                        GoogleRefreshToken = @refreshToken,
                                        IsGoogleAccount = 1,
                                        UpdatedAt = GETDATE()
                                    WHERE UserId = @userId";

                                using (SqlCommand updateCommand = new SqlCommand(updateQuery, connection))
                                {
                                    updateCommand.Parameters.AddWithValue("@googleId", userInfo.GoogleId);
                                    updateCommand.Parameters.AddWithValue("@fullName", userInfo.FullName);
                                    updateCommand.Parameters.AddWithValue("@profilePictureUrl", userInfo.ProfilePictureUrl ?? (object)DBNull.Value);
                                    updateCommand.Parameters.AddWithValue("@refreshToken", userInfo.RefreshToken);
                                    updateCommand.Parameters.AddWithValue("@userId", userId);
                                    updateCommand.ExecuteNonQuery();
                                }
                                SecurityAuditLogger.LogUserRegistration(existingUsername, userInfo.Email, "Google Link");
                            }
                            else
                            {
                                // Already linked - just update refresh token
                                string updateTokenQuery = @"
                                    UPDATE Users 
                                    SET GoogleRefreshToken = @refreshToken,
                                        UpdatedAt = GETDATE()
                                    WHERE UserId = @userId";

                                using (SqlCommand updateTokenCommand = new SqlCommand(updateTokenQuery, connection))
                                {
                                    updateTokenCommand.Parameters.AddWithValue("@refreshToken", userInfo.RefreshToken);
                                    updateTokenCommand.Parameters.AddWithValue("@userId", userId);
                                    updateTokenCommand.ExecuteNonQuery();
                                }
                            }

                            return userId;
                        }
                    }
                }

                // User doesn't exist - create new account with Google info
                string insertQuery = @"
                    INSERT INTO Users (Username, Email, PasswordHash, GoogleId, FullName, ProfilePictureUrl, IsGoogleAccount, GoogleRefreshToken)
                    VALUES (@username, @email, NULL, @googleId, @fullName, @profilePictureUrl, 1, @refreshToken);
                    SELECT CAST(SCOPE_IDENTITY() as int);";

                using (SqlCommand insertCommand = new SqlCommand(insertQuery, connection))
                {
                    // Generate username from email (before @ symbol)
                    string username = userInfo.Email.Split('@')[0];
                    
                    insertCommand.Parameters.AddWithValue("@username", username);
                    insertCommand.Parameters.AddWithValue("@email", userInfo.Email);
                    insertCommand.Parameters.AddWithValue("@googleId", userInfo.GoogleId);
                    insertCommand.Parameters.AddWithValue("@fullName", userInfo.FullName);
                    insertCommand.Parameters.AddWithValue("@profilePictureUrl", userInfo.ProfilePictureUrl ?? (object)DBNull.Value);
                    insertCommand.Parameters.AddWithValue("@refreshToken", userInfo.RefreshToken);

                    int newUserId = (int)insertCommand.ExecuteScalar();
                    SecurityAuditLogger.LogUserRegistration(username, userInfo.Email, "Google");
                    return newUserId;
                }
            }
        }

        /// <summary>
        /// Get user ID from stored refresh token
        /// </summary>
        public static int? GetUserIdFromRefreshToken(string refreshToken)
        {
            string connectionString = @"Server=(localdb)\MSSQLLocalDB;Database=PhishAlertDB;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=False;";

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();

                string query = "SELECT UserId FROM Users WHERE GoogleRefreshToken = @refreshToken";

                using (SqlCommand command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@refreshToken", refreshToken);

                    object result = command.ExecuteScalar();
                    if (result != null && result != DBNull.Value)
                    {
                        return Convert.ToInt32(result);
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Start local HTTP listener to capture OAuth callback
        /// </summary>
        private static void StartLocalHttpListener()
        {
            try
            {
                httpListener = new HttpListener();
                httpListener.Prefixes.Add("http://127.0.0.1:8080/");
                httpListener.Start();
                
                // Start listening for requests in background
                System.Threading.Tasks.Task.Run(() => ListenForCallback());
            }
            catch (Exception ex)
            {
                throw new Exception("Failed to start local HTTP listener. Port 8080 may be in use.", ex);
            }
        }

        /// <summary>
        /// Listen for OAuth callback from Google
        /// </summary>
        private static void ListenForCallback()
        {
            try
            {
                HttpListenerContext context = httpListener.GetContext();
                HttpListenerRequest request = context.Request;

                // Extract authorization code from query string
                string code = request.QueryString["code"];
                if (!string.IsNullOrEmpty(code))
                {
                    receivedAuthorizationCode = code;
                }

                // Send response to browser
                HttpListenerResponse response = context.Response;
                string responseString = "<html><body><h1>Authentication Successful!</h1><p>You can close this window and return to the application.</p></body></html>";
                byte[] buffer = System.Text.Encoding.UTF8.GetBytes(responseString);
                response.ContentLength64 = buffer.Length;
                response.OutputStream.Write(buffer, 0, buffer.Length);
                response.OutputStream.Close();
            }
            catch (Exception ex)
            {
                // Log error but don't throw - we'll handle timeout in WaitForAuthorizationCodeAsync
                System.Diagnostics.Debug.WriteLine($"Error in ListenForCallback: {ex.Message}");
            }
        }

        /// <summary>
        /// Wait for authorization code from callback with timeout
        /// </summary>
        private static async Task<string> WaitForAuthorizationCodeAsync()
        {
            // Wait up to 2 minutes for user to complete authentication
            var timeout = TimeSpan.FromMinutes(2);
            var startTime = DateTime.Now;

            while (DateTime.Now - startTime < timeout)
            {
                if (!string.IsNullOrEmpty(receivedAuthorizationCode))
                {
                    return receivedAuthorizationCode;
                }
                await System.Threading.Tasks.Task.Delay(500);
            }

            return null;
        }

        /// <summary>
        /// Stop the local HTTP listener
        /// </summary>
        private static void StopLocalHttpListener()
        {
            if (httpListener != null && httpListener.IsListening)
            {
                httpListener.Stop();
                httpListener.Close();
                httpListener = null;
            }
        }
    }
}
