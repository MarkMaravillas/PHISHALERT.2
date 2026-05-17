using System;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace PHISHALERT
{
    internal static class Program
    {
        // Connection string targeting the application database with SSL/TLS encryption
        private static string connectionString = @"Server=(localdb)\MSSQLLocalDB;Database=PhishAlertDB;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=False;";

        // Connection string targeting the system master database with SSL/TLS encryption
        private static string masterConnectionString = @"Server=(localdb)\MSSQLLocalDB;Database=master;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=False;";

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Safely set up database and tables on launch automatically
            InitializeDatabase();

            // Check for stored Google refresh token and attempt silent login
            Form1 mainForm = new Form1();

            if (TokenStorageService.HasStoredToken())
            {
                try
                {
                    string refreshToken = TokenStorageService.GetStoredRefreshToken();
                    if (!string.IsNullOrEmpty(refreshToken))
                    {
                        // Try to refresh the access token on a background thread to avoid
                        // blocking the UI thread / causing a deadlock by waiting on an async Task.
                        string accessToken = null;
                        try
                        {
                            accessToken = System.Threading.Tasks.Task.Run(() => GoogleAuthService.RefreshAccessTokenAsync(refreshToken)).GetAwaiter().GetResult();
                        }
                        catch
                        {
                            accessToken = null;
                        }

                        // Get user ID from refresh token
                        int? userId = GoogleAuthService.GetUserIdFromRefreshToken(refreshToken);

                        if (userId.HasValue)
                        {
                            // Auto-login successful
                            mainForm.SetLoggedIn(true);
                        }
                    }
                }
                catch
                {
                    // Silent refresh failed, clear token and show login
                    TokenStorageService.ClearStoredToken();
                }
            }

            // Launches your main form interface layout
            Application.Run(mainForm);
        }

        private static void InitializeDatabase()
        {
            try
            {
                // Step 1: Connect to 'master' to ensure the database itself exists
                using (SqlConnection masterConnection = new SqlConnection(masterConnectionString))
                {
                    masterConnection.Open();

                    string createDbQuery = @"
                        IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = 'PhishAlertDB')
                        BEGIN
                            CREATE DATABASE PhishAlertDB;
                        END;";

                    using (SqlCommand command = new SqlCommand(createDbQuery, masterConnection))
                    {
                        command.ExecuteNonQuery();
                    }
                }

                // Step 2: Connect directly to 'PhishAlertDB' to check/build the table schema
                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    connection.Open();

                    // This matches your complete automated .sql script layout perfectly
                    string createTableQuery = @"
                        IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='Users' AND xtype='U')
                        BEGIN
                            CREATE TABLE Users (
                                UserId INT IDENTITY(1,1) PRIMARY KEY,
                                Username NVARCHAR(100) NOT NULL UNIQUE,
                                Email NVARCHAR(255) NOT NULL UNIQUE,
                                PasswordHash NVARCHAR(MAX) NULL,
                                GoogleId NVARCHAR(255) NULL UNIQUE,
                                FullName NVARCHAR(255) NULL,
                                ProfilePictureUrl NVARCHAR(MAX) NULL,
                                IsGoogleAccount BIT DEFAULT 0,
                                GoogleRefreshToken NVARCHAR(MAX) NULL,
                                CreatedAt DATETIME DEFAULT GETDATE(),
                                UpdatedAt DATETIME DEFAULT GETDATE()
                            );

                            -- Auto-provision optimized search indexes on startup
                            CREATE INDEX IDX_Users_Email ON Users(Email);
                            CREATE INDEX IDX_Users_Username ON Users(Username);
                            CREATE INDEX IDX_Users_GoogleId ON Users(GoogleId);
                        END
                        ELSE
                        BEGIN
                          -- Add new columns if they don't exist (for existing databases)
                          IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'GoogleId')
                          BEGIN
                            ALTER TABLE Users ADD GoogleId NVARCHAR(255) NULL UNIQUE;
                          END;
                          IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'FullName')
                          BEGIN
                            ALTER TABLE Users ADD FullName NVARCHAR(255) NULL;
                          END;
                          IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'ProfilePictureUrl')
                          BEGIN
                            ALTER TABLE Users ADD ProfilePictureUrl NVARCHAR(MAX) NULL;
                          END;
                          IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'IsGoogleAccount')
                          BEGIN
                            ALTER TABLE Users ADD IsGoogleAccount BIT DEFAULT 0;
                          END;
                          IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'GoogleRefreshToken')
                          BEGIN
                            ALTER TABLE Users ADD GoogleRefreshToken NVARCHAR(MAX) NULL;
                          END;

                          -- Make PasswordHash nullable for Google accounts
                          DECLARE @IsNullable BIT = 0;
                          SELECT @IsNullable = is_nullable FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'PasswordHash';
                          IF @IsNullable = 0
                          BEGIN
                            ALTER TABLE Users ALTER COLUMN PasswordHash NVARCHAR(MAX) NULL;
                          END;

                          -- Create index if it doesn't exist
                          IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IDX_Users_GoogleId' AND object_id = OBJECT_ID('Users'))
                          BEGIN
                            CREATE INDEX IDX_Users_GoogleId ON Users(GoogleId);
                          END;
                        END;";

                    using (SqlCommand command = new SqlCommand(createTableQuery, connection))
                    {
                        command.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                // Clear warning popup if LocalDB runtime is missing or throwing driver faults
                MessageBox.Show("Database Initialization Error: " + ex.Message, "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}