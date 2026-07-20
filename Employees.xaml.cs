using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Linq.Expressions;
using System.Data;

namespace DineOps
{
    /// <summary>
    /// Interaction logic for Employees.xaml
    /// </summary>
    public partial class Employees : UserControl
    {
        public Employees()
        {
            InitializeComponent();
            this.IsVisibleChanged += Employees_IsVisibleChanged;
        }

        private void Employees_IsVisibleChanged(object sender,DependencyPropertyChangedEventArgs e)
        {
            if (this.IsVisible)
            {
                LoadAllEmployees();
            }
        }

        private void btnAddEmp_Click(object sender, RoutedEventArgs e)
        {
            try
            {

                string empId = txtEmpID.Text.Trim();
                string fullName = txtFullName.Text.Trim();
                string role = txtRole.Text.Trim();
                string phone = txtPhone.Text.Trim();
                string email = txtEmail.Text.Trim();
                string hireDateText = txtHireDate.Text.Trim();
                string status = txtStatus.Text.Trim();
                string hourlyText = txtHourlyRate.Text.Trim();
                string overtimeText = txtOvertimeRate.Text.Trim();

                //We start validation

                //empID

                if (string.IsNullOrWhiteSpace(empId))
                {
                    MessageBox.Show("Please enter an Employee ID", "Missing Info", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if(empId.Length > 20)
                {
                    MessageBox.Show("Employee ID cannot exceed 20 characters", "Invalid ID", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                foreach(char c in empId)
                {
                    if(!char.IsLetterOrDigit(c) && c !='-' && c != '_')
                    {
                        MessageBox.Show("Employee ID can only contain letters, digits, dashes, or underscores", "Invalid ID", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }

                //Full Name

                if (String.IsNullOrWhiteSpace(fullName))
                {
                    MessageBox.Show("Please enter the employee's full name.", "Missing Info", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if(fullName.Length > 80)
                {
                    MessageBox.Show("Full Name cannot exceed 80 characters", "Invalid Name", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                //Role

                if (role.Length > 40)
                {
                    MessageBox.Show("Role cannot exceed 40 characters", "Invalid Role", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                //Phone

                if (!string.IsNullOrWhiteSpace(phone))
                {
                    int digitCount = 0;
                    foreach(char c in phone)
                    {
                        if (char.IsDigit(c))
                        {
                            digitCount++;
                        }
                    }

                    if (digitCount < 7 || digitCount > 15)
                    {
                        MessageBox.Show("Phone number must contain between 7 and 15 digits.", "Invalid Phone", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }

                //Email

                if (!string.IsNullOrWhiteSpace(email))
                {
                    bool validEmail = false;

                    try
                    {
                        var addr = new System.Net.Mail.MailAddress(email);
                        validEmail = addr.Address.Equals(email, StringComparison.OrdinalIgnoreCase) && email.Contains(".");
                    }
                    catch
                    {

                    }

                    if (!validEmail)
                    {
                        MessageBox.Show("Please enter a valid email address.", "Invalid Email", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    email = email.ToLowerInvariant();
                }

                //Hire Date

                string hireDate = "";
                if (!string.IsNullOrWhiteSpace(hireDateText))
                {
                    string[] formats = { "yyyy-MM-dd","yyyy/MM/dd" ,"MM/dd/yyyy", "M/d/yyyy", "dd/MM/yyyy", "d/M/yyyy" };
                    if(!DateTime.TryParseExact(hireDateText,formats,CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dt))
                    {
                        MessageBox.Show("Please enter a valid Hire Date (e.g. 2026-04-24).", "Invalid Date", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    if(dt > DateTime.Today.AddDays(30))
                    {
                        MessageBox.Show("Hire Date cannot be more than 30 days in the future.", "Invalid Date", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    if(dt<new DateTime(1950, 1, 1))
                    {
                        MessageBox.Show("Hire Date is too far in the past.", "Invalid Date", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    hireDate = dt.ToString("yyyy-MM-dd");
                }

                //Status

                string[] allowedStatuses = { "Active", "Inactive", "On Leave", "Terminated" };
                if (!string.IsNullOrWhiteSpace(status))
                {
                    string matched = "";
                    foreach(string s in allowedStatuses)
                    {
                        if (s.Equals(status, StringComparison.OrdinalIgnoreCase))
                        {
                            matched = s;
                            break;
                        }
                    }

                    if (matched == "")
                    {
                        MessageBox.Show($"Status must be one of: {string.Join(",", allowedStatuses)}.", "Invalid Status", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                     }

                    status = matched;
                }

                //Hourly Rate

                double? hourlyRate = null;
                if (!string.IsNullOrWhiteSpace(hourlyText))
                { 
                    if(!double.TryParse(hourlyText,NumberStyles.Any,CultureInfo.InvariantCulture,out double hr) || hr<0 || hr > 500)
                    {
                        MessageBox.Show("Hourly Rate must be a valid number between 0 and 500","Invalid Rate",MessageBoxButton.OK,MessageBoxImage.Warning);
                        return;
                    }

                    hourlyRate = Math.Round(hr, 2);
                }

                //Overtime Rate

                double? overtimeRate = null;
                if (!string.IsNullOrWhiteSpace(overtimeText))
                {
                    if(!double.TryParse(overtimeText,NumberStyles.Any,CultureInfo.InvariantCulture,out double ot) || ot < 0 || ot > 1000)
                    {
                        MessageBox.Show("Overtime must be a valid number between 0 and 1000", "Invalid Rate", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    overtimeRate = Math.Round(ot, 2);
                }

                if(hourlyRate.HasValue && overtimeRate.HasValue && overtimeRate.Value < hourlyRate.Value)
                {
                    MessageBox.Show("Overtime Rate cannot be lower than Hourly Rate.", "Invalid Rate", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                //Creating Connection

                using var conn = DatabaseHelper.CreateConnection();

                using(var check = conn.CreateCommand())
                {
                    check.CommandText = "SELECT 1 FROM Employees WHERE EmployeeID = @id LIMIT 1";
                    check.Parameters.AddWithValue("@id", empId);

                    if (check.ExecuteScalar() != null)
                    {
                        MessageBox.Show($"An employee with ID '{empId}' already exists","Duplicate ID",MessageBoxButton.OK,MessageBoxImage.Warning);
                        return;
                    }
                }

                using var cmd = conn.CreateCommand();

                cmd.CommandText = @"INSERT INTO Employees(EmployeeID,Name,Role,Phone,Email,HireDate,Status,HourlyRate,OvertimeRate)
                                    VALUES(@id,@name,@role,@phone,@email,@hireDate,@status,@hourlyRate,@overtimeRate)";


                cmd.Parameters.AddWithValue("@id", empId);
                cmd.Parameters.AddWithValue("@name", fullName);
                cmd.Parameters.AddWithValue("@role", string.IsNullOrWhiteSpace(role) ? (object)DBNull.Value : role);
                cmd.Parameters.AddWithValue("@phone", string.IsNullOrWhiteSpace(phone) ? (object)DBNull.Value : phone);
                cmd.Parameters.AddWithValue("@email", string.IsNullOrWhiteSpace(email) ? (object)DBNull.Value : email);
                cmd.Parameters.AddWithValue("@hireDate", string.IsNullOrWhiteSpace(hireDate) ? (object)DBNull.Value : hireDate);
                cmd.Parameters.AddWithValue("@status", string.IsNullOrWhiteSpace(status) ? (object)DBNull.Value : status);
                cmd.Parameters.AddWithValue("@hourlyRate", hourlyRate.HasValue ? (object)hourlyRate.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@overtimeRate", overtimeRate.HasValue ? (object)overtimeRate.Value : DBNull.Value);

                cmd.ExecuteNonQuery();

                MessageBox.Show("Employee added successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
                txtEmpID.Text = "";
                txtFullName.Text = "";
                txtRole.Text = "";
                txtPhone.Text = "";
                txtEmail.Text = "";
                txtHireDate.Text = "";
                txtStatus.Text = "";
                txtHourlyRate.Text = "";
                txtOvertimeRate.Text = "";

                LoadAllEmployees();

            }
            catch(SqliteException ex)
            {
                MessageBox.Show($"Database error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }catch(Exception ex)
            {
                MessageBox.Show($"Unexpected error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadAllEmployees()
        {
            using var conn = DatabaseHelper.CreateConnection();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT * FROM Employees ORDER BY Name ASC";

            DataTable dt = ReadToDataTable(cmd);
            dgEmployees.ItemsSource = dt.DefaultView;
        }

        private DataTable ReadToDataTable(SqliteCommand cmd)
        {
            DataTable dt = new DataTable();
            using var reader = cmd.ExecuteReader();

            for(int i = 0; i < reader.FieldCount; i++)
            {
                dt.Columns.Add(reader.GetName(i));
            }

            while (reader.Read())
            {
                DataRow row = dt.NewRow();
                for(int i = 0; i < reader.FieldCount; i++)
                {
                    row[i] = reader.IsDBNull(i) ? "" : reader.GetValue(i);
                }
                dt.Rows.Add(row);
            }

            return dt;
        }

        private void btnShowEmp_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtEmpSearch.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter an Employee ID or Name to search.", "Search", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = DatabaseHelper.CreateConnection();

                using var cmd = conn.CreateCommand();

                cmd.CommandText = "SELECT * FROM Employees WHERE EmployeeID = @keyword";
                cmd.Parameters.AddWithValue("@keyword", keyword);

                DataTable dt = ReadToDataTable(cmd);

                if (dt.Rows.Count == 0)
                {
                    using var nameCmd = conn.CreateCommand();
                    nameCmd.CommandText = "SELECT * FROM Employees WHERE Name LIKE @name ORDER BY Name ASC";
                    nameCmd.Parameters.AddWithValue("@name", $"%{keyword}%");

                    dt = ReadToDataTable(nameCmd);
                }

            

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show($"No employees found matching '{keyword}'.","Search",MessageBoxButton.OK,MessageBoxImage.Information);
                    return;
                }
                dgEmployees.ItemsSource = dt.DefaultView;
            }
            catch (SqliteException ex)
            {
                MessageBox.Show($"Database error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Unexpected error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void btnDeleteEmp_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtEmpSearch.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {

                    MessageBox.Show("Please enter an Employee ID or exact Name to delete.", "Delete", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                MessageBoxResult confirm = MessageBox.Show($"Are you sure you want to delete the employee matching '{keyword}'?","Confirm Delete",MessageBoxButton.YesNo,MessageBoxImage.Warning);

                if(confirm != MessageBoxResult.Yes)
                {
                    return;
                }

                using var conn = DatabaseHelper.CreateConnection();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM Employees WHERE EmployeeID = @keyword OR Name = @keyword COLLATE NOCASE";
                cmd.Parameters.AddWithValue("@keyword",keyword);

                int rowsAffected = cmd.ExecuteNonQuery();

                if (rowsAffected == 0)
                {
                    MessageBox.Show($"No employee found matching '{keyword}'.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show($"Successfully deleted {rowsAffected} employee record(s).", "Deleted", MessageBoxButton.OK, MessageBoxImage.Information);
                    txtEmpSearch.Text = "";
                    LoadAllEmployees();
                }
            }
            catch (SqliteException ex)
            {
                MessageBox.Show($"Database error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Unexpected error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void btnShowAllEmp_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                LoadAllEmployees();
            }
            catch (SqliteException ex)
            {
                MessageBox.Show($"Database error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Unexpected error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void btnUpdFind_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtUpdSearch.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter an Employee ID or Name to search.", "Search", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = DatabaseHelper.CreateConnection();

                using var cmd = conn.CreateCommand();

                cmd.CommandText = "SELECT * FROM Employees WHERE EmployeeID = @keyword OR Name = @keyword";
                cmd.Parameters.AddWithValue("@keyword", keyword);

                DataTable dt = ReadToDataTable(cmd);

               

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show($"No employees found matching '{keyword}'.", "Search", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                dgEmployees.ItemsSource = dt.DefaultView;

                if (dt.Rows.Count > 1)
                {
                    MessageBox.Show($"Found {dt.Rows.Count} employees with the name '{keyword}'. Please enter the exact Employee ID instead.","Multiple Matches",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return;
                }
                DataRow row = dt.Rows[0];

                txtUpdEmpID.Text = row["EmployeeID"].ToString();
                txtUpdFullName.Text = row["Name"].ToString();
                txtUpdRole.Text = row["Role"].ToString();
                txtUpdPhone.Text = row["Phone"].ToString();
                txtUpdEmail.Text = row["Email"].ToString();
                txtUpdHireDate.Text = row["HireDate"].ToString();
                txtUpdStatus.Text = row["Status"].ToString();
                txtUpdHourlyRate.Text = row["HourlyRate"].ToString();
                txtUpdOvertimeRate.Text = row["OvertimeRate"].ToString();

            }
            catch (SqliteException ex)
            {
                MessageBox.Show($"Database error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Unexpected error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void btnUpdateEmp_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string empId = txtUpdEmpID.Text.Trim();

                if (string.IsNullOrWhiteSpace(empId))
                {
                    MessageBox.Show("Please enter an Employee ID to update. Use Find first to load an employee.","Missing ID",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return;
                }

                string fullName = txtUpdFullName.Text.Trim();
                string role = txtUpdRole.Text.Trim();
                string phone = txtUpdPhone.Text.Trim();
                string email = txtUpdEmail.Text.Trim();
                string hireDateText = txtUpdHireDate.Text.Trim();
                string status = txtUpdStatus.Text.Trim();
                string hourlyText = txtUpdHourlyRate.Text.Trim();
                string overtimeText = txtUpdOvertimeRate.Text.Trim();

                var updateFields = new List<string>();
                var parameters = new List<(string paramName, object value)>();

                void AddField(string column,string paramName,object value)
                {
                    updateFields.Add($"{column}=@{paramName}");
                    parameters.Add((paramName,value));
                }

                //Full Name

                if (!string.IsNullOrWhiteSpace(fullName))
                {
                    if (fullName.Length>80)
                    {
                        MessageBox.Show("Full Name cannot exceed 80 characters.", "Invalid Name", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    AddField("Name", "name", fullName);
                }

                //Role

                if (!string.IsNullOrWhiteSpace(role))
                {
                    if (role.Length>40)
                    {
                        MessageBox.Show("Role cannot exceed 40 characters.", "Invalid Role", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    AddField("Role", "role", role);
                }

                //Phone

                if (!string.IsNullOrWhiteSpace(phone))
                {
                    int digitCount = 0;
                    foreach(char c in phone)
                    {
                        if (char.IsDigit(c)) digitCount++;
                    }

                    if(digitCount < 7 || digitCount > 15)
                    {
                        MessageBox.Show("Phone number must contain between 7 and 15 digits.", "Invalid Phone", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                    }

                    AddField("Phone", "phone",phone);
                }

                //Email

                if (!string.IsNullOrWhiteSpace(email))
                {
                    bool validEmail = false;

                    try
                    {
                        var addr = new System.Net.Mail.MailAddress(email);
                        validEmail = addr.Address.Equals(email, StringComparison.OrdinalIgnoreCase) && email.Contains(".");
                    }
                    catch { }

                    if (!validEmail)
                    {
                        MessageBox.Show("Please enter a valid email address.", "Invalid Email", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    AddField("Email","email",email.ToLowerInvariant());
                }

                //Hire Date

                if (!string.IsNullOrWhiteSpace(hireDateText))
                {
                    string[] formats = { "yyyy-MM-dd","yyyy/MM/dd","MM/dd/yyyy","M/d/yyyy","dd/MM/yyyy","d/M/yyyy" };

                    if(!DateTime.TryParseExact(hireDateText,formats,CultureInfo.InvariantCulture,DateTimeStyles.None, out DateTime dt))
                    {
                        MessageBox.Show("Please enter a valid Hire Date (e.g. 2026-04-24).", "Invalid Date", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    if(dt > DateTime.Today.AddDays(30))
                    {
                        MessageBox.Show("Hire Date cannot be more than 30 days in the future.", "Invalid Date", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    if(dt<new DateTime(1950, 1, 1))
                    {
                        MessageBox.Show("Hire Date is too far in the past", "Invalid Date", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    AddField("HireDate","hireDate",dt.ToString("yyyy-MM-dd"));
                }

                //Status

                if (!string.IsNullOrWhiteSpace(status))
                {
                    string[] allowedStatuses = { "Active", "Inactive", "On Leave", "Terminated" };
                    string matched = "";
                    foreach(string s in allowedStatuses)
                    {
                        if (s.Equals(status, StringComparison.OrdinalIgnoreCase))
                        {
                            matched = s;
                            break;
                        }
                    }

                    if (matched == "")
                    {
                        MessageBox.Show($"Staus must be one of :{string.Join(",", allowedStatuses)}.", "Invalid Status", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    AddField("Status","status",matched);
                }

                //Hourly Rate

                double? newHourlyRate = null;

                if (!string.IsNullOrWhiteSpace(hourlyText)){
                    if(!double.TryParse(hourlyText,NumberStyles.Any,CultureInfo.InvariantCulture,out double hr) || hr<0 || hr > 500)
                    {
                        MessageBox.Show("Hourly Rate must be a valid number between 0 and 500.", "Invalid Rate", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    newHourlyRate = Math.Round(hr, 2);
                    AddField("HourlyRate", "hourlyRate", newHourlyRate.Value);
                }

                //Overtime Rate

                double? newOvertimeRate = null;

                if (!string.IsNullOrWhiteSpace(overtimeText))
                {
                    if(!double.TryParse(overtimeText,NumberStyles.Any,CultureInfo.InvariantCulture,out double ot) || ot<0 || ot > 1000)
                    {
                        MessageBox.Show("Overtime Rate must be a valid number between 0 and 1000.", "Invalid Rate", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    newOvertimeRate = Math.Round(ot, 2);
                    AddField("OvertimeRate", "overtimeRate", newOvertimeRate.Value);
                }

                if(newHourlyRate.HasValue && newOvertimeRate.HasValue)
                {
                    using var readConn = DatabaseHelper.CreateConnection();

                    using var rateCmd = readConn.CreateCommand();

                    rateCmd.CommandText = "SELECT HourlyRate, OvertimeRate FROM Employees WHERE EmployeeID = @id";
                    rateCmd.Parameters.AddWithValue("@id", empId);

                    using var reader = rateCmd.ExecuteReader();
                    if (reader.Read())
                    {
                        double finalHourly = newHourlyRate ?? (reader.IsDBNull(0) ? 0 : reader.GetDouble(0));
                        double finalOvertime = newOvertimeRate ?? (reader.IsDBNull(1) ? 0 : reader.GetDouble(1));

                        if(finalHourly>0 && finalOvertime > 0 && finalOvertime < finalHourly)
                        {
                            MessageBox.Show("Overtime Rate cannot be lower than Hourly Rate.", "Invalid Rate", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }
                    }
                }

                if (updateFields.Count == 0)
                {
                    MessageBox.Show("Please provide at least one field to update.", "No Changes", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                MessageBoxResult confirm = MessageBox.Show($"Update employee '{empId}' with the provided values?", "Confirm Update", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (confirm != MessageBoxResult.Yes)
                {
                    return;
                }

                using var conn = DatabaseHelper.CreateConnection();

                using var cmd = conn.CreateCommand();

                cmd.CommandText = $"UPDATE Employees SET {string.Join(",",updateFields)} WHERE EmployeeID = @id";

                foreach(var(paramName,value)in parameters)
                {
                    cmd.Parameters.AddWithValue($"@{paramName}", value);
                }

                cmd.Parameters.AddWithValue("@id", empId);

                int rowsAffected = cmd.ExecuteNonQuery();

                if (rowsAffected == 0)
                {
                    MessageBox.Show($"No employee found with ID '{empId}'.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("Employee updated successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);

                    txtUpdSearch.Text = "";
                    txtUpdEmpID.Text = "";
                    txtUpdFullName.Text = "";
                    txtUpdRole.Text = "";
                    txtUpdPhone.Text = "";
                    txtUpdEmail.Text = "";
                    txtUpdHireDate.Text = "";
                    txtUpdStatus.Text = "";
                    txtUpdHourlyRate.Text = "";
                    txtUpdOvertimeRate.Text = "";

                    LoadAllEmployees();
                }

            }
            catch (SqliteException ex)
            {
                MessageBox.Show($"Database error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Unexpected error : {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
