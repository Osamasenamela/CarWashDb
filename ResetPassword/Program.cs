using Microsoft.Data.SqlClient;
using BCrypt.Net;

var connectionString = @"Server=LAPTOP-I2O8VIFN\SQLEXPRESS03;Database=CarWashDB;Trusted_Connection=True;TrustServerCertificate=True";
var newPassword = "Admin@123";
var hash = BCrypt.Net.BCrypt.HashPassword(newPassword);

Console.WriteLine($"Generated hash: {hash}");
Console.WriteLine($"Hash length: {hash.Length}");

using var conn = new SqlConnection(connectionString);
conn.Open();

// Insert Manager User
string insertManager = @"
    IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'manager')
    BEGIN
        INSERT INTO Users (Username, PasswordHash, FullName, Email, PhoneNumber, IsActive, CreatedDate)
        VALUES ('manager', @Hash, 'System Manager', 'manager@test.com', '0123456789', 1, GETDATE());

        DECLARE @ManagerID INT = SCOPE_IDENTITY();
        
        INSERT INTO UserRoles (UserID, RoleID) VALUES (@ManagerID, (SELECT RoleID FROM Roles WHERE RoleName = 'Manager'));
        PRINT 'Manager account created. Username: manager | Password: Password123!';
    END
    ELSE
    BEGIN
        UPDATE Users SET PasswordHash = @Hash WHERE Username = 'manager';
        PRINT 'Manager account already exists. Password reset to: Password123!';
    END";

using (SqlCommand cmd = new SqlCommand(insertManager, conn))
{
    cmd.Parameters.AddWithValue("@Hash", hash);
    cmd.ExecuteNonQuery();
}

// Insert Cashier User
string insertCashier = @"
    IF NOT EXISTS (SELECT 1 FROM Users WHERE Username = 'cashier')
    BEGIN
        INSERT INTO Users (Username, PasswordHash, FullName, Email, PhoneNumber, IsActive, CreatedDate)
        VALUES ('cashier', @Hash, 'System Cashier', 'cashier@test.com', '0123456789', 1, GETDATE());

        DECLARE @CashierID INT = SCOPE_IDENTITY();
        
        INSERT INTO UserRoles (UserID, RoleID) VALUES (@CashierID, (SELECT RoleID FROM Roles WHERE RoleName = 'Cashier'));
        PRINT 'Cashier account created. Username: cashier | Password: Password123!';
    END
    ELSE
    BEGIN
        UPDATE Users SET PasswordHash = @Hash WHERE Username = 'cashier';
        PRINT 'Cashier account already exists. Password reset to: Password123!';
    END";

using (SqlCommand cmd = new SqlCommand(insertCashier, conn))
{
    cmd.Parameters.AddWithValue("@Hash", hash);
    cmd.ExecuteNonQuery();
}

// Verify
using var verifyCmd = new SqlCommand("SELECT Username, LEN(PasswordHash) as HashLength, PasswordHash FROM Users WHERE Username IN ('admin', 'manager', 'cashier')", conn);
using var reader = verifyCmd.ExecuteReader();
while (reader.Read())
{
    Console.WriteLine($"Username: {reader["Username"]}, Hash length: {reader["HashLength"]}, Hash: {reader["PasswordHash"]}");
}
