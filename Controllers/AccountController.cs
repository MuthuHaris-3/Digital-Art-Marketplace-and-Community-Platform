using Microsoft.AspNetCore.Mvc;
using heart.Models;
using Microsoft.Data.SqlClient;
using System.Security.Cryptography;
using System.Text;

namespace heart.Controllers
{
    public class AccountController : Controller
    {
        private readonly IConfiguration _configuration;

        public AccountController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View(new SignupViewModel());
        }

        [HttpPost]
        public async Task<IActionResult> Register(SignupViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string connectionString = _configuration.GetConnectionString("DefaultConnection")!;
            
            try 
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    await conn.OpenAsync();
                    
                    // Check if email already exists
                    string checkSql = "SELECT COUNT(1) FROM Users WHERE Email = @Email";
                    using (SqlCommand checkCmd = new SqlCommand(checkSql, conn))
                    {
                        checkCmd.Parameters.AddWithValue("@Email", model.Email);
                        int exists = (int)await checkCmd.ExecuteScalarAsync();
                        if (exists > 0)
                        {
                            ModelState.AddModelError("Email", "Email already registered.");
                            return View(model);
                        }
                    }

                    if (!string.IsNullOrEmpty(model.FullName) && model.FullName.Equals("Heart Admin", StringComparison.OrdinalIgnoreCase))
                    {
                        ModelState.AddModelError("FullName", "This name is reserved for the administrator.");
                        return View(model);
                    }

                    string sql = @"INSERT INTO Users (Role, Email, UserName, PasswordHash, IsActive, CreatedAt, FullName) 
                                   VALUES (@Role, @Email, @UserName, @PasswordHash, 1, GETDATE(), @FullName)";

                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@Role", model.Role);
                        cmd.Parameters.AddWithValue("@Email", model.Email);
                        cmd.Parameters.AddWithValue("@UserName", model.UserName);
                        cmd.Parameters.AddWithValue("@PasswordHash", HashPassword(model.Password));
                        cmd.Parameters.AddWithValue("@FullName", (object)model.FullName ?? DBNull.Value);

                        await cmd.ExecuteNonQueryAsync();
                    }
                }
                
                // Redirect to Login or Home after success
                return RedirectToAction("Index", "Home"); 
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Registration failed: " + ex.Message);
                return View(model);
            }
        }

        private string HashPassword(string password)
        {
            if (string.IsNullOrEmpty(password)) return "";
            using (var sha256 = SHA256.Create())
            {
                var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password.Trim()));
                var builder = new StringBuilder();
                for (int i = 0; i < bytes.Length; i++)
                {
                    builder.Append(bytes[i].ToString("x2"));
                }
                return builder.ToString();
            }
        }
    }
}
