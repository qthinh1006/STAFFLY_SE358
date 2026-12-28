using Microsoft.Data.SqlClient;
using StafflyApp.Data.Interfaces;
using Microsoft.EntityFrameworkCore;
using StafflyApp.Helpers;
using StafflyApp.Models;
using System;
using System.Linq;

namespace StafflyApp.Data.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly StafflyDbContext _context;

        public UserRepository(StafflyDbContext context)
        {
            _context = context;
        }

        // Ghi Audit Logs
        public static void LogAction(int? userId, string action, string detail)
        {
            try
            {
                using (var conn = new SqlConnection(DatabaseConfig.ConnectionString))
                {
                    string query = @"INSERT INTO AuditLogs (UserID, Action, Detail, Timestamp) 
                                   VALUES (@UserID, @Action, @Detail, @Timestamp)";

                    var cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@UserID", (object)userId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Action", action);
                    cmd.Parameters.AddWithValue("@Detail", detail);
                    cmd.Parameters.AddWithValue("@Timestamp", DateTime.Now);

                    conn.Open();
                    cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("LogAction Error: " + ex.Message);
            }
        }

        public User? AuthenticateUser(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password)) return null;
            using var db = new StafflyDbContext();
            using var transaction = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable);
            var user = db.Users.SingleOrDefault(u => u.Username == username.Trim());
            if (user == null || !user.IsActive || user.FailedLoginAttempts >= 5) return null;
            bool valid;
            try { valid = PasswordHelper.VerifyPassword(password, user.Password ?? ""); }
            catch { valid = false; }
            if (!valid)
            {
                user.FailedLoginAttempts++;
                db.SaveChanges(); transaction.Commit();
                return null;
            }
            user.FailedLoginAttempts = 0;
            db.AuditLogs.Add(new AuditLog { UserID = user.UserID, Action = "LOGIN",
                Detail = $"User {user.Username} logged in successfully.", Timestamp = DateTime.Now });
            db.SaveChanges(); transaction.Commit();
            return user;
        }

        public static void UpgradeLegacyPasswords()
        {
            using var db = new StafflyDbContext();
            foreach (var user in db.Users.ToList())
            {
                if (!string.IsNullOrEmpty(user.Password) && !user.Password.StartsWith("$2"))
                {
                    user.Password = PasswordHelper.HashPassword(user.Password);
                    user.IsDefaultPassword = true;
                }
                user.TempPasswordPlain = null;
            }
            db.SaveChanges();
        }

        public Employee? GetEmployeeByUserId(int userId)
        {
            var user = _context.Users.Find(userId);
            if (user != null && user.EmployeeID.HasValue)
            {
                return _context.Employees.Find(user.EmployeeID.Value);
            }
            return null;
        }

        // Tạo mới tài khoản với mật khẩu được mã hóa
        public bool AddUser(User newUser, string plainPassword)
        {
            try
            {
                using (var conn = new SqlConnection(DatabaseConfig.ConnectionString))
                {
                    string hashedPassword = PasswordHelper.HashPassword(plainPassword);

                    string query = @"INSERT INTO Users (Username, Password, RoleID, EmployeeID, IsActive) 
                             VALUES (@Username, @Password, @RoleID, @EmployeeID, 1)";

                    var cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@Username", newUser.Username);
                    cmd.Parameters.AddWithValue("@Password", hashedPassword);
                    cmd.Parameters.AddWithValue("@RoleID", (object)newUser.RoleID ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@EmployeeID", (object)newUser.EmployeeID ?? DBNull.Value);

                    conn.Open();
                    int rows = cmd.ExecuteNonQuery();

                    if (rows > 0)
                    {
                        LogAction(UserSession.Instance.UserID, "CREATE_USER", $"Created user: {newUser.Username}");
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("AddUser Error: " + ex.Message);
            }
            return false;
        }
        public bool RequestResetPassword(string username)
        {
            if (string.IsNullOrWhiteSpace(username)) return false;

            try
            {
                using (var conn = new SqlConnection(DatabaseConfig.ConnectionString))
                {
                    // Bật cờ yêu cầu lên 1, xóa mật khẩu tạm cũ nếu có
                    string query = @"UPDATE Users 
                             SET IsResetRequested = 1, TempPasswordPlain = NULL 
                             WHERE LOWER(Username) = @Username";

                    var cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@Username", username.Trim().ToLower());

                    conn.Open();
                    int rows = cmd.ExecuteNonQuery();
                    if (rows > 0)
                    {
                        LogAction(null, "REQUEST_RESET_PASS", $"User {username} requested password reset.");
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("RequestResetPassword Error: " + ex.Message);
            }
            return false;
        }
    }
}
