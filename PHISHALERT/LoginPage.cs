using Microsoft.Data.SqlClient; // Added for SQL Server LocalDB connectivity
using System;
using System.Drawing;
using System.Net;
using System.Net.Mail;
using System.Text.RegularExpressions; // For email validation
using System.Windows.Forms;

namespace PHISHALERT
{
    public partial class LoginPage : UserControl
    {
        private TextBox txtUsername;
        private TextBox txtPassword;
        private Button btnLogin;
        private Button btnGoogleSignIn;
        private Label lblTitle;
        private Label lblSubtitle;
        private Label lblUsername;
        private Label lblPassword;
        private Label lblSignUp;
        private Panel pnlLoginContainer;
        private Panel pnlForm;

        // Login throttling
        private static int failedLoginAttempts = 0;
        private static DateTime? cooldownUntil = null;
        private const int MAX_LOGIN_ATTEMPTS = 5;
        private const int COOLDOWN_MINUTES = 5;
        private Timer loginCooldownTimer;

        public LoginPage()
        {
            InitializeComponent();
            // Initialize cooldown timer
            loginCooldownTimer = new Timer();
            loginCooldownTimer.Interval = 1000; // check every second
            loginCooldownTimer.Tick += LoginCooldownTimer_Tick;
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();

            // Main container
            this.pnlLoginContainer = new Panel
            {
                BackColor = Color.FromArgb(245, 235, 220),
                Dock = DockStyle.Fill,
                Padding = new Padding(50)
            };

            // Form panel
            this.pnlForm = new Panel
            {
                BackColor = Color.FromArgb(255, 255, 255),
                Width = 400,
                Height = 500,
                AutoSize = false,
                Anchor = AnchorStyles.None
            };

            // Title
            this.lblTitle = new Label
            {
                Text = "PhishAlert",
                Font = new Font("Segoe UI", 28, FontStyle.Bold),
                ForeColor = Color.FromArgb(101, 67, 33),
                AutoSize = true,
                Location = new Point(50, 30)
            };

            // Subtitle
            this.lblSubtitle = new Label
            {
                Text = "Email Scanner Login",
                Font = new Font("Segoe UI", 12, FontStyle.Regular),
                ForeColor = Color.FromArgb(100, 100, 100),
                AutoSize = true,
                Location = new Point(50, 75)
            };

            // Username label
            this.lblUsername = new Label
            {
                Text = "Username or Email",
                Font = new Font("Segoe UI", 11, FontStyle.Regular),
                ForeColor = Color.FromArgb(50, 50, 50),
                AutoSize = true,
                Location = new Point(50, 125)
            };

            // Username textbox
            this.txtUsername = new TextBox
            {
                Font = new Font("Segoe UI", 11, FontStyle.Regular),
                Width = 300,
                Height = 40,
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(50, 150)
            };

            // Password label
            this.lblPassword = new Label
            {
                Text = "Password",
                Font = new Font("Segoe UI", 11, FontStyle.Regular),
                ForeColor = Color.FromArgb(50, 50, 50),
                AutoSize = true,
                Location = new Point(50, 205)
            };

            // Password textbox
            this.txtPassword = new TextBox
            {
                Font = new Font("Segoe UI", 11, FontStyle.Regular),
                Width = 300,
                Height = 40,
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(50, 230),
                UseSystemPasswordChar = true
            };

            // Login button
            this.btnLogin = new Button
            {
                Text = "Log In",
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(218, 165, 32),
                ForeColor = Color.FromArgb(50, 50, 50),
                FlatStyle = FlatStyle.Flat,
                FlatAppearance = { BorderSize = 0 },
                Width = 300,
                Height = 45,
                Location = new Point(50, 295),
                Cursor = Cursors.Hand
            };
            this.btnLogin.Click += new EventHandler(this.btnLogin_Click);

            // Google Sign In button
            this.btnGoogleSignIn = new Button
            {
                Text = "Sign in with Google",
                Font = new Font("Segoe UI", 11, FontStyle.Regular),
                BackColor = Color.White,
                ForeColor = Color.FromArgb(75, 75, 75),
                FlatStyle = FlatStyle.Flat,
                FlatAppearance = { BorderSize = 1, BorderColor = Color.FromArgb(200, 200, 200) },
                Width = 300,
                Height = 45,
                Location = new Point(50, 345),
                Cursor = Cursors.Hand,
                ImageAlign = ContentAlignment.MiddleLeft,
                TextAlign = ContentAlignment.MiddleCenter
            };
            this.btnGoogleSignIn.Click += new EventHandler(this.btnGoogleSignIn_Click);

            // Sign up link
            this.lblSignUp = new Label
            {
                Text = "Don't have an account? Sign Up",
                Font = new Font("Segoe UI", 10, FontStyle.Regular),
                ForeColor = Color.FromArgb(70, 130, 180),
                AutoSize = true,
                Location = new Point(50, 410),
                Cursor = Cursors.Hand
            };
            this.lblSignUp.Click += new EventHandler(this.lblSignUp_Click);

            // Add controls to form panel
            this.pnlForm.Controls.Add(this.lblTitle);
            this.pnlForm.Controls.Add(this.lblSubtitle);
            this.pnlForm.Controls.Add(this.lblUsername);
            this.pnlForm.Controls.Add(this.txtUsername);
            this.pnlForm.Controls.Add(this.lblPassword);
            this.pnlForm.Controls.Add(this.txtPassword);
            this.pnlForm.Controls.Add(this.btnLogin);
            this.pnlForm.Controls.Add(this.btnGoogleSignIn);
            this.pnlForm.Controls.Add(this.lblSignUp);

            // Center the form panel
            this.pnlLoginContainer.Controls.Add(this.pnlForm);

            // Add main container to user control
            this.Controls.Add(this.pnlLoginContainer);

            // Center form on resize
            this.Resize += (sender, e) => CenterForm();

            this.Name = "LoginPage";
            this.Size = new Size(1200, 700);
            this.ResumeLayout(false);
        }

        private void CenterForm()
        {
            if (pnlForm != null && pnlLoginContainer != null)
            {
                int x = (pnlLoginContainer.Width - pnlForm.Width) / 2;
                int y = (pnlLoginContainer.Height - pnlForm.Height) / 2;
                pnlForm.Location = new Point(Math.Max(0, x), Math.Max(0, y));
            }
        }

        private void btnLogin_Click(object sender, EventArgs e)
        {
            // If currently in cooldown, block attempts
            if (cooldownUntil.HasValue && DateTime.Now < cooldownUntil.Value)
            {
                TimeSpan remaining = cooldownUntil.Value - DateTime.Now;
                MessageBox.Show($"Too many failed login attempts. Please wait {remaining.Minutes}m {remaining.Seconds}s before trying again.", "Account Locked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                btnLogin.Enabled = false;
                if (!loginCooldownTimer.Enabled) loginCooldownTimer.Start();
                return;
            }

            string identifier = txtUsername.Text; // This text box handles username or email inputs
            string enteredPassword = txtPassword.Text;

            if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrWhiteSpace(enteredPassword))
            {
                MessageBox.Show("Please enter your credentials.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Validate if identifier appears to be an email, ensure it's valid format
            if (identifier.Contains("@") && !IsValidEmail(identifier))
            {
                MessageBox.Show("Please enter a valid email address or username.", "Invalid Email Format", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string connectionString = @"Server=(localdb)\MSSQLLocalDB;Database=PhishAlertDB;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=False;";

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                try
                {
                    connection.Open();

                    // This query searches both the Username and Email columns for a match and retrieves the user's email for OTP
                    string selectQuery = "SELECT PasswordHash, Email, IsGoogleAccount FROM Users WHERE Username = @identifier OR Email = @identifier";

                    using (SqlCommand command = new SqlCommand(selectQuery, connection))
                    {
                        command.Parameters.AddWithValue("@identifier", identifier);

                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            if (reader.Read()) // Matching credential found
                            {
                                int pwIdx = reader.GetOrdinal("PasswordHash");
                                int emailIdx = reader.GetOrdinal("Email");
                                int isGoogleIdx = reader.GetOrdinal("IsGoogleAccount");

                                bool isGoogleAccount = false;
                                if (!reader.IsDBNull(isGoogleIdx))
                                {
                                    try { isGoogleAccount = reader.GetBoolean(isGoogleIdx); } catch { isGoogleAccount = false; }
                                }

                                string storedHash = reader.IsDBNull(pwIdx) ? null : reader.GetString(pwIdx);
                                string userEmail = reader.IsDBNull(emailIdx) ? null : reader.GetString(emailIdx);

                                // If no local password is set (e.g., Google-only account), don't attempt password verify
                                if (string.IsNullOrEmpty(storedHash))
                                {
                                    SecurityAuditLogger.LogLoginFailure(identifier, "No local password (use Google or password recovery)", "Password");
                                    MessageBox.Show("This account does not have a local password. Use Google sign-in or reset your password.", "Sign-in Method", MessageBoxButtons.OK, MessageBoxIcon.Warning);

                                    // Treat this as a failed attempt (throttle) if desired
                                    failedLoginAttempts++;
                                    int remainingAttemptsForInfo = Math.Max(0, MAX_LOGIN_ATTEMPTS - failedLoginAttempts);
                                    if (failedLoginAttempts >= MAX_LOGIN_ATTEMPTS)
                                    {
                                        cooldownUntil = DateTime.Now.AddMinutes(COOLDOWN_MINUTES);
                                        btnLogin.Enabled = false;
                                        if (!loginCooldownTimer.Enabled) loginCooldownTimer.Start();
                                        MessageBox.Show($"Too many failed login attempts. You are locked out for {COOLDOWN_MINUTES} minutes.", "Account Locked", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                    }
                                    else
                                    {
                                        MessageBox.Show($"Invalid credentials entered. You have {remainingAttemptsForInfo} attempts remaining.", "Access Denied", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                    }

                                    return;
                                }

                                // Compare the plain-text login attempt against the hashed string
                                if (BCrypt.Net.BCrypt.Verify(enteredPassword, storedHash))
                                {
                                    // BEFORE finalizing login require OTP verification
                                    if (string.IsNullOrEmpty(userEmail))
                                    {
                                        // Cannot send OTP without an email address
                                        SecurityAuditLogger.LogSecurityError("OTP Send Failed", $"No email on record for user '{identifier}'");
                                        MessageBox.Show("No email address configured for this account. Cannot complete OTP verification.", "OTP Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                        return;
                                    }

                                    string authCode = GenerateOTP();
                                    DateTime expiry = DateTime.Now.AddMinutes(5);

                                    bool emailSent = SendOTPEmail(userEmail, authCode);
                                    if (!emailSent)
                                    {
                                        SecurityAuditLogger.LogSecurityError("OTP Send Failed", $"Failed to send OTP to '{userEmail}' for user '{identifier}'");
                                        MessageBox.Show("Failed to send OTP to your email. Please try again later.", "OTP Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                        return;
                                    }

                                    SecurityAuditLogger.LogOTPGenerated(userEmail, "Login");

                                    // Prompt user to enter the authorization code
                                    using (OtpVerificationForm otpForm = new OtpVerificationForm(authCode, expiry, userEmail))
                                    {
                                        otpForm.ShowDialog();
                                        if (!otpForm.IsVerified)
                                        {
                                            SecurityAuditLogger.LogLoginFailure(identifier, "OTP verification failed", "Password+OTP");

                                            // Treat OTP failure as a failed login attempt
                                            failedLoginAttempts++;
                                            int remainingAttempts = Math.Max(0, MAX_LOGIN_ATTEMPTS - failedLoginAttempts);
                                            if (failedLoginAttempts >= MAX_LOGIN_ATTEMPTS)
                                            {
                                                cooldownUntil = DateTime.Now.AddMinutes(COOLDOWN_MINUTES);
                                                btnLogin.Enabled = false;
                                                if (!loginCooldownTimer.Enabled) loginCooldownTimer.Start();
                                                MessageBox.Show($"Too many failed login attempts. You are locked out for {COOLDOWN_MINUTES} minutes.", "Account Locked", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                            }
                                            else
                                            {
                                                MessageBox.Show($"OTP verification failed. You have {remainingAttempts} attempts remaining.", "OTP Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                            }

                                            return;
                                        }
                                    }

                                    // OTP verified - finalize login
                                    SecurityAuditLogger.LogLoginSuccess(identifier, "Password+OTP");
                                    MessageBox.Show("Login Successful! Welcome back.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);

                                    // Reset throttling on success
                                    failedLoginAttempts = 0;
                                    cooldownUntil = null;
                                    if (loginCooldownTimer.Enabled) loginCooldownTimer.Stop();

                                    var mainForm = this.FindForm() as Form1;
                                    if (mainForm != null)
                                    {
                                        mainForm.SetLoggedIn(true);
                                        mainForm.ShowDashboard();
                                    }
                                }
                                else
                                {
                                    SecurityAuditLogger.LogLoginFailure(identifier, "Invalid credentials", "Password");
                                    // Increment failed attempts and enforce cooldown if needed
                                    failedLoginAttempts++;
                                    int remainingAttempts = Math.Max(0, MAX_LOGIN_ATTEMPTS - failedLoginAttempts);
                                    if (failedLoginAttempts >= MAX_LOGIN_ATTEMPTS)
                                    {
                                        cooldownUntil = DateTime.Now.AddMinutes(COOLDOWN_MINUTES);
                                        btnLogin.Enabled = false;
                                        if (!loginCooldownTimer.Enabled) loginCooldownTimer.Start();
                                        MessageBox.Show($"Too many failed login attempts. You are locked out for {COOLDOWN_MINUTES} minutes.", "Account Locked", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                    }
                                    else
                                    {
                                        MessageBox.Show($"Invalid credentials entered. You have {remainingAttempts} attempts remaining.", "Access Denied", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                    }
                                }
                            }
                            else // No matching user profile
                            {
                                SecurityAuditLogger.LogLoginFailure(identifier, "User not found", "Password");
                                // Increment failed attempts and enforce cooldown if needed
                                failedLoginAttempts++;
                                int remainingAttempts = Math.Max(0, MAX_LOGIN_ATTEMPTS - failedLoginAttempts);
                                if (failedLoginAttempts >= MAX_LOGIN_ATTEMPTS)
                                {
                                    cooldownUntil = DateTime.Now.AddMinutes(COOLDOWN_MINUTES);
                                    btnLogin.Enabled = false;
                                    if (!loginCooldownTimer.Enabled) loginCooldownTimer.Start();
                                    MessageBox.Show($"Too many failed login attempts. You are locked out for {COOLDOWN_MINUTES} minutes.", "Account Locked", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                }
                                else
                                {
                                    MessageBox.Show($"Invalid credentials entered. You have {remainingAttempts} attempts remaining.", "Access Denied", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                }
                            }
                        }
                    }
                }
                catch (SqlException ex)
                {
                    MessageBox.Show("Database error: " + ex.Message, "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void lblSignUp_Click(object sender, EventArgs e)
        {
            // Navigate to Sign Up page
            var mainForm = this.FindForm() as Form1;
            if (mainForm != null)
            {
                mainForm.ShowSignUp();
            }
        }

        private async void btnGoogleSignIn_Click(object sender, EventArgs e)
        {
            try
            {
                // Disable button during authentication
                btnGoogleSignIn.Enabled = false;
                btnGoogleSignIn.Text = "Authenticating...";

                // Authenticate with Google
                var userInfo = await GoogleAuthService.AuthenticateAsync();

                // After Google authentication, require an authorization code sent to user's email
                // Generate authorization code and send to user's email
                string authCode = GenerateOTP();
                DateTime expiry = DateTime.Now.AddMinutes(5);

                bool emailSent = SendOTPEmail(userInfo.Email, authCode);
                if (!emailSent)
                {
                    MessageBox.Show("Failed to send authorization code to your email. Cannot complete Google sign-in.", "Authorization Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                SecurityAuditLogger.LogOTPGenerated(userInfo.Email, "GoogleLogin");

                // Prompt user to enter the authorization code
                using (OtpVerificationForm otpForm = new OtpVerificationForm(authCode, expiry, userInfo.Email))
                {
                    otpForm.ShowDialog();
                    if (!otpForm.IsVerified)
                    {
                        MessageBox.Show("Authorization code verification failed. Google sign-in aborted.", "Authorization Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }

                // Handle authentication (link to existing account or create new)
                int userId = GoogleAuthService.HandleGoogleAuthentication(userInfo);

                // Store refresh token securely
                TokenStorageService.StoreRefreshToken(userInfo.RefreshToken);
                SecurityAuditLogger.LogLoginSuccess(userInfo.Email, "Google");

                MessageBox.Show($"Successfully logged in as {userInfo.FullName}!", "Google Login Successful", MessageBoxButtons.OK, MessageBoxIcon.Information);

                // Navigate to dashboard
                var mainForm = this.FindForm() as Form1;
                if (mainForm != null)
                {
                    mainForm.SetLoggedIn(true);
                    mainForm.ShowDashboard();
                }
            }
            catch (Exception ex)
            {
                SecurityAuditLogger.LogLoginFailure("Unknown", ex.Message, "Google");
                MessageBox.Show("Google authentication failed: " + ex.Message, "Authentication Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                // Re-enable button
                btnGoogleSignIn.Enabled = true;
                btnGoogleSignIn.Text = "Sign in with Google";
            }
        }

        private string GenerateOTP()
        {
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create())
            {
                byte[] bytes = new byte[4];
                rng.GetBytes(bytes);
                int randomValue = BitConverter.ToInt32(bytes, 0);
                randomValue = Math.Abs(randomValue % 900000) + 100000;
                return randomValue.ToString();
            }
        }

        private bool SendOTPEmail(string email, string otp)
        {
            try
            {
                string gmailEmail, appPassword;
                if (!CredentialVault.GetGmailCredentials(out gmailEmail, out appPassword))
                {
                    SecurityAuditLogger.LogCredentialAccess("GmailApp", false);
                    MessageBox.Show("Gmail credentials not configured. Unable to send authorization code.", "Credential Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }

                SecurityAuditLogger.LogCredentialAccess("GmailApp", true);

                MailMessage mail = new MailMessage();
                try
                {
                    mail.From = new MailAddress(gmailEmail, "PhishAlert Security");
                }
                catch (ArgumentException)
                {
                    SecurityAuditLogger.LogSecurityError("OTP Email Send Failed", "Configured Gmail address is invalid or empty.");
                    MessageBox.Show("Configured Gmail address is invalid. Please update the Gmail credentials.", "Credential Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }

                try
                {
                    mail.To.Add(email);
                }
                catch (FormatException)
                {
                    SecurityAuditLogger.LogSecurityError("OTP Email Send Failed", $"Invalid recipient email: {email}");
                    MessageBox.Show("The recipient email address appears invalid.", "Email Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }

                mail.Subject = "PhishAlert Authorization Code";
                mail.IsBodyHtml = true;
                mail.Body = $@"
                    <div style='font-family: Arial, sans-serif; padding: 20px; border: 1px solid #ddd; max-width: 500px;'>
                        <h2 style='color: #654321;'>PhishAlert Authorization</h2>
                        <p>Use the following code to complete your Google sign-in:</p>
                        <div style='font-size: 24px; font-weight: bold; background-color: #f5ebe4; padding: 10px; text-align: center; margin: 20px 0;'>
                            {otp}
                        </div>
                        <p style='color: #888; font-size: 12px;'>This code expires in 5 minutes.</p>
                    </div>";

                SmtpClient smtp = new SmtpClient("smtp.gmail.com");
                smtp.Port = 587;
                smtp.Credentials = new NetworkCredential(gmailEmail, appPassword);
                smtp.EnableSsl = true;

                smtp.Send(mail);
                return true;
            }
            catch (Exception ex)
            {
                SecurityAuditLogger.LogSecurityError("OTP Email Send Failed", ex.Message);
                MessageBox.Show("Failed to send authorization code: " + ex.Message, "SMTP Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private void LoginCooldownTimer_Tick(object sender, EventArgs e)
        {
            if (cooldownUntil.HasValue)
            {
                if (DateTime.Now >= cooldownUntil.Value)
                {
                    // Cooldown expired
                    cooldownUntil = null;
                    failedLoginAttempts = 0;
                    btnLogin.Enabled = true;
                    loginCooldownTimer.Stop();
                    MessageBox.Show("Login lockout period has ended. You may try signing in again.", "Lockout Ended", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    // Optionally update UI or keep disabled
                    btnLogin.Enabled = false;
                }
            }
            else
            {
                // No cooldown active - ensure timer stopped
                if (loginCooldownTimer.Enabled)
                    loginCooldownTimer.Stop();
            }
        }

        private bool IsValidEmail(string email)
        {
            try
            {
                // RFC 5322 simplified email validation regex
                string emailPattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
                return Regex.IsMatch(email, emailPattern);
            }
            catch
            {
                return false;
            }
        }
    }
}