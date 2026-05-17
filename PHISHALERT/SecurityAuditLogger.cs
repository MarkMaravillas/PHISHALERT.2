using System;
using System.Diagnostics;

namespace PHISHALERT
{
    /// <summary>
    /// Security audit logging service for tracking security-relevant events.
    /// Uses Windows Event Log for persistent, tamper-evident logging.
    /// No sensitive data (passwords, tokens, OTPs) is logged.
    /// </summary>
    public static class SecurityAuditLogger
    {
        private const string EventSourceName = "PhishAlert Security";
        private const string EventLogName = "Application";
        private static bool _eventLogEnabled = true;

        static SecurityAuditLogger()
        {
            // Ensure event source exists
            try
            {
                if (!EventLog.SourceExists(EventSourceName))
                {
                    EventLog.CreateEventSource(EventSourceName, EventLogName);
                }
            }
            catch (Exception ex)
            {
                // If event log creation fails (e.g., no admin privileges), disable event log logging
                _eventLogEnabled = false;
                Debug.WriteLine($"Event Log not available: {ex.Message}. Logging to Debug output only.");
            }
        }

        /// <summary>
        /// Logs a successful login attempt.
        /// </summary>
        /// <param name="username">Username or email of the user</param>
        /// <param name="loginMethod">Method used (Password, Google, etc.)</param>
        public static void LogLoginSuccess(string username, string loginMethod = "Password")
        {
            try
            {
                string message = $"Login successful for user '{SanitizeInput(username)}' via {SanitizeInput(loginMethod)}";
                if (_eventLogEnabled)
                {
                    EventLog.WriteEntry(EventSourceName, message, EventLogEntryType.Information, 1001);
                }
                Debug.WriteLine($"[AUDIT] {message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to log login success: {ex.Message}");
            }
        }

        /// <summary>
        /// Logs a failed login attempt.
        /// </summary>
        /// <param name="username">Username or email attempted</param>
        /// <param name="reason">Reason for failure (Invalid credentials, Account not found, etc.)</param>
        /// <param name="loginMethod">Method attempted (Password, Google, etc.)</param>
        public static void LogLoginFailure(string username, string reason, string loginMethod = "Password")
        {
            try
            {
                string message = $"Login failed for user '{SanitizeInput(username)}' via {SanitizeInput(loginMethod)}. Reason: {SanitizeInput(reason)}";
                if (_eventLogEnabled)
                {
                    EventLog.WriteEntry(EventSourceName, message, EventLogEntryType.Warning, 1002);
                }
                Debug.WriteLine($"[AUDIT] {message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to log login failure: {ex.Message}");
            }
        }

        /// <summary>
        /// Logs OTP generation event.
        /// </summary>
        /// <param name="email">Email address where OTP was sent</param>
        /// <param name="purpose">Purpose of OTP (Registration, Password Reset, etc.)</param>
        public static void LogOTPGenerated(string email, string purpose = "Registration")
        {
            try
            {
                string message = $"OTP generated and sent to '{SanitizeInput(email)}' for {SanitizeInput(purpose)}";
                if (_eventLogEnabled)
                {
                    EventLog.WriteEntry(EventSourceName, message, EventLogEntryType.Information, 2001);
                }
                Debug.WriteLine($"[AUDIT] {message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to log OTP generation: {ex.Message}");
            }
        }

        /// <summary>
        /// Logs OTP verification event.
        /// </summary>
        /// <param name="email">Email address associated with OTP</param>
        /// <param name="success">Whether verification was successful</param>
        /// <param name="reason">Reason for failure if applicable</param>
        public static void LogOTPVerification(string email, bool success, string reason = null)
        {
            try
            {
                string message = success
                    ? $"OTP verified successfully for '{SanitizeInput(email)}'"
                    : $"OTP verification failed for '{SanitizeInput(email)}'. Reason: {SanitizeInput(reason)}";

                EventLogEntryType entryType = success ? EventLogEntryType.Information : EventLogEntryType.Warning;
                int eventId = success ? 2002 : 2003;

                if (_eventLogEnabled)
                {
                    EventLog.WriteEntry(EventSourceName, message, entryType, eventId);
                }
                Debug.WriteLine($"[AUDIT] {message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to log OTP verification: {ex.Message}");
            }
        }

        /// <summary>
        /// Logs user registration event.
        /// </summary>
        /// <param name="username">Username of new user</param>
        /// <param name="email">Email of new user</param>
        /// <param name="registrationMethod">Method used (Email, Google, etc.)</param>
        public static void LogUserRegistration(string username, string email, string registrationMethod = "Email")
        {
            try
            {
                string message = $"New user registered: Username='{SanitizeInput(username)}', Email='{SanitizeInput(email)}' via {SanitizeInput(registrationMethod)}";
                if (_eventLogEnabled)
                {
                    EventLog.WriteEntry(EventSourceName, message, EventLogEntryType.Information, 3001);
                }
                Debug.WriteLine($"[AUDIT] {message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to log user registration: {ex.Message}");
            }
        }

        /// <summary>
        /// Logs password change event.
        /// </summary>
        /// <param name="username">Username of user changing password</param>
        public static void LogPasswordChange(string username)
        {
            try
            {
                string message = $"Password changed for user '{SanitizeInput(username)}'";
                if (_eventLogEnabled)
                {
                    EventLog.WriteEntry(EventSourceName, message, EventLogEntryType.Information, 4001);
                }
                Debug.WriteLine($"[AUDIT] {message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to log password change: {ex.Message}");
            }
        }

        /// <summary>
        /// Logs logout event.
        /// </summary>
        /// <param name="username">Username of user logging out</param>
        public static void LogLogout(string username)
        {
            try
            {
                string message = $"User '{SanitizeInput(username)}' logged out";
                if (_eventLogEnabled)
                {
                    EventLog.WriteEntry(EventSourceName, message, EventLogEntryType.Information, 1003);
                }
                Debug.WriteLine($"[AUDIT] {message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to log logout: {ex.Message}");
            }
        }

        /// <summary>
        /// Logs security-related errors or exceptions.
        /// </summary>
        /// <param name="eventDescription">Description of the security event</param>
        /// <param name="details">Additional details (sanitized)</param>
        public static void LogSecurityError(string eventDescription, string details = null)
        {
            try
            {
                string message = $"Security Error: {SanitizeInput(eventDescription)}";
                if (!string.IsNullOrEmpty(details))
                {
                    message += $". Details: {SanitizeInput(details)}";
                }
                if (_eventLogEnabled)
                {
                    EventLog.WriteEntry(EventSourceName, message, EventLogEntryType.Error, 5001);
                }
                Debug.WriteLine($"[AUDIT] {message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to log security error: {ex.Message}");
            }
        }

        /// <summary>
        /// Logs credential access events.
        /// </summary>
        /// <param name="credentialType">Type of credential accessed</param>
        /// <param name="success">Whether access was successful</param>
        public static void LogCredentialAccess(string credentialType, bool success)
        {
            try
            {
                string message = success
                    ? $"Credential access successful for '{SanitizeInput(credentialType)}'"
                    : $"Credential access failed for '{SanitizeInput(credentialType)}'";

                EventLogEntryType entryType = success ? EventLogEntryType.Information : EventLogEntryType.Warning;
                int eventId = success ? 6001 : 6002;

                if (_eventLogEnabled)
                {
                    EventLog.WriteEntry(EventSourceName, message, entryType, eventId);
                }
                Debug.WriteLine($"[AUDIT] {message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to log credential access: {ex.Message}");
            }
        }

        /// <summary>
        /// Sanitizes input to prevent injection attacks in logs.
        /// Removes or replaces potentially dangerous characters.
        /// </summary>
        /// <param name="input">Input string to sanitize</param>
        /// <returns>Sanitized string</returns>
        private static string SanitizeInput(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return "[EMPTY]";
            }

            // Remove newlines and tabs to prevent log injection
            string sanitized = input.Replace("\r", "").Replace("\n", "").Replace("\t", " ");

            // Truncate if too long (max 256 chars for event log messages)
            if (sanitized.Length > 256)
            {
                sanitized = sanitized.Substring(0, 253) + "...";
            }

            return sanitized;
        }
    }
}
