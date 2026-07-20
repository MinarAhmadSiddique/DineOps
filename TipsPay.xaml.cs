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
using System.Data;
using System.Globalization;

namespace DineOps
{
    /// <summary>
    /// Interaction logic for TipsPay.xaml
    /// </summary>
    public partial class TipsPay : UserControl
    {
        public TipsPay()
        {
            InitializeComponent();
            this.IsVisibleChanged += TipsPay_IsVisibleChanged;
        }

        private void TipsPay_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (this.IsVisible)
            {
                LoadTodayTips();
                LoadTodaySnapshot();
            }
        }

        private void btnSaveTip_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtTipEmp.Text.Trim();
                string tipsInput = txtTipAmount.Text.Trim();
                string dateInput = txtTipDate.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter an Employee ID or Name.", "Missing Employee", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (string.IsNullOrWhiteSpace(tipsInput))
                {
                    MessageBox.Show("Please enter a tip amount.", "Missing Tips", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if(!double.TryParse(tipsInput,NumberStyles.Any,CultureInfo.InvariantCulture,out double tips) || tips < 0)
                {
                    MessageBox.Show("Tips must be a valid non-negative number (e.g. 75.50).","Invalid Tips",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return;
                }

                if (tips > 5000)
                {
                    MessageBoxResult bigTip = MessageBox.Show($"This tip amount (${tips:F2}) is unusually high. Is that correct?", "Large Tip Warning", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if(bigTip != MessageBoxResult.Yes)
                    {
                        return;
                    }
                }

                tips = Math.Round(tips, 2);

                string dateIso;

                if (string.IsNullOrEmpty(dateInput))
                {
                    dateIso = DateTime.Today.ToString("yyyy-MM-dd");
                }
                else
                {
                    string[] formats = { "yyyy-MM-dd", "yyyy/MM/dd", "MM/dd/yyyy", "M/d/yyyy", "dd/MM/yyyy", "d/M/yyyy" };
                    if (!DateTime.TryParseExact(dateInput, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedDate)) 
                    {
                        MessageBox.Show("Date is not valid. USe format YYYY-MM-DD (e.g. 2026-04-26), or leave blank for today.","Invalid Date",MessageBoxButton.OK,MessageBoxImage.Warning);
                        return;
                    }

                    if(parsedDate > DateTime.Today)
                    {
                        MessageBox.Show("Tips date cannot be in the future.", "Invalid Date", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    if (parsedDate < DateTime.Today.AddDays(-90))
                    {
                        MessageBoxResult oldDate = MessageBox.Show($"This date ({parsedDate:yyyy-MM-dd}) is more than 90 days ago. Save anyway?","Old Date Warning",MessageBoxButton.YesNo,MessageBoxImage.Warning);
                        if(oldDate != MessageBoxResult.Yes)
                        {
                            return;
                        }
                    }
                    dateIso = parsedDate.ToString("yyyy-MM-dd");
                }

                using var conn = DatabaseHelper.CreateConnection();


                string empId = "";
                string empName = "";
                string empStatus = "";
                int matchCount = 0;

                using(var findCmd = conn.CreateCommand())
                {
                    findCmd.CommandText = "SELECT EmployeeID, Name, Status FROM Employees WHERE EmployeeID = @keyword OR Name = @keyword COLLATE NOCASE";
                    findCmd.Parameters.AddWithValue("@keyword", keyword);

                    using var reader = findCmd.ExecuteReader();
                    while (reader.Read())
                    {
                        empId = reader.GetString(0);
                        empName = reader.GetString(1);
                        empStatus = reader.IsDBNull(2) ? "" : reader.GetString(2) ;
                        matchCount++;
                    }
                }

                if(matchCount == 0)
                {
                    MessageBox.Show($"No employee found with ID or Name '{keyword}'.","Not Found",MessageBoxButton.OK,MessageBoxImage.Information);
                    return;
                }

                if(matchCount > 1)
                {
                    MessageBox.Show($"Found {matchCount} employees matching '{keyword}'. Please use the exact Employee ID.","Multiple Matches",MessageBoxButton.OK,MessageBoxImage.Information);
                    return;
                }

                if (empStatus.Equals("Terminated", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show($"'{empName}' is marked as Terminated and cannot have new tips recorded.", "Cannot Save", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using(var dupCheck = conn.CreateCommand())
                {
                    dupCheck.CommandText = "SELECT COUNT(*), COALESCE(SUM(Tips),0) FROM TipsPay WHERE EmployeeID = @id AND Date =@date";
                    dupCheck.Parameters.AddWithValue("@id", empId);
                    dupCheck.Parameters.AddWithValue("@date", dateIso);

                    using var reader = dupCheck.ExecuteReader();
                    if (reader.Read())
                    {
                        long existingCount = reader.GetInt64(0);
                        double existingTotal = reader.IsDBNull(1) ? 0 : reader.GetDouble(1);

                        if(existingCount > 0)
                        {
                            MessageBoxResult dupConfirm = MessageBox.Show($"'{empName}' already has {existingCount} tip record(s) totaling ${existingTotal:F2} on {dateIso}.\n\n " + "Add this as an additional record?", "Existing Tips Found", MessageBoxButton.YesNo, MessageBoxImage.Question);
                            if(dupConfirm != MessageBoxResult.Yes)
                            {
                                return;
                            }
                        }
                    }
                }

                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"INSERT INTO TipsPay (EmployeeID, Name, Tips, Date)
                            VALUES (@id, @name, @tips, @date)";
                cmd.Parameters.AddWithValue("@id", empId);
                cmd.Parameters.AddWithValue("@name", empName);
                cmd.Parameters.AddWithValue("@tips", tips);
                cmd.Parameters.AddWithValue("@date", dateIso);

                cmd.ExecuteNonQuery();

                MessageBox.Show($"Recorded ${tips:F2} in tips for '{empName}' on {dateIso}.", "Saved",
                    MessageBoxButton.OK, MessageBoxImage.Information);

                txtTipEmp.Text = "";
                txtTipAmount.Text = "";
                txtTipDate.Text = "";

                LoadTodayTips();
                LoadTodaySnapshot();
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

        private void LoadTodayTips()
        {
            try
            {
                string today = DateTime.Today.ToString("yyyy-MM-dd");

                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM TipsPay WHERE Date = @date ORDER BY TipsID DESC";
                cmd.Parameters.AddWithValue("@date", today);

                DataTable dt = ReadToDataTable(cmd);
                dgTips.ItemsSource = dt.DefaultView;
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

        private DataTable ReadToDataTable(SqliteCommand cmd)
        {
            DataTable dt = new DataTable();
            using var reader = cmd.ExecuteReader();
            for (int i = 0; i < reader.FieldCount; i++)
                dt.Columns.Add(reader.GetName(i));
            while (reader.Read())
            {
                DataRow row = dt.NewRow();
                for (int i = 0; i < reader.FieldCount; i++)
                    row[i] = reader.IsDBNull(i) ? "" : reader.GetValue(i);
                dt.Rows.Add(row);
            }
            return dt;
        }

        private void btnShowAllTips_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM TipsPay ORDER BY Date DESC, TipsID DESC";

                DataTable dt = ReadToDataTable(cmd);
                dgTips.ItemsSource = dt.DefaultView;

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show("No tip records found yet.", "No Records", MessageBoxButton.OK, MessageBoxImage.Information);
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

        private void btnDeleteTip_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtTipIDDelete.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter a Tips ID to delete.", "Delete", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!int.TryParse(keyword, out int tipsId))
                {
                    MessageBox.Show("Please enter a valid numeric Tips ID. Names are not accepted here to prevent accidentally deleting multiple records.",
                        "Invalid Tips ID", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                // Look up the record before deleting so the confirmation can show what's about to be lost
                string empName = "";
                double tips = 0;
                string date = "";
                bool found = false;

                using (var lookup = conn.CreateCommand())
                {
                    lookup.CommandText = "SELECT Name, Tips, Date FROM TipsPay WHERE TipsID = @id";
                    lookup.Parameters.AddWithValue("@id", tipsId);

                    using var reader = lookup.ExecuteReader();
                    if (reader.Read())
                    {
                        empName = reader.IsDBNull(0) ? "" : reader.GetString(0);
                        tips = reader.IsDBNull(1) ? 0 : reader.GetDouble(1);
                        date = reader.IsDBNull(2) ? "" : reader.GetString(2);
                        found = true;
                    }
                }

                if (!found)
                {
                    MessageBox.Show($"No tip record found with ID {tipsId}.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                MessageBoxResult confirm = MessageBox.Show(
                    $"Permanently delete this tip record?\n\n" +
                    $"Tips ID: {tipsId}\n" +
                    $"Employee: {empName}\n" +
                    $"Date: {date}\n" +
                    $"Amount: ${tips:F2}\n\n" +
                    "This will affect payroll history and cannot be undone.",
                    "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (confirm != MessageBoxResult.Yes) return;

                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM TipsPay WHERE TipsID = @id";
                cmd.Parameters.AddWithValue("@id", tipsId);

                int rowsAffected = cmd.ExecuteNonQuery();

                if (rowsAffected == 0)
                {
                    MessageBox.Show($"No tip record found with ID {tipsId}.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show($"Tip record {tipsId} for '{empName}' has been deleted.", "Deleted", MessageBoxButton.OK, MessageBoxImage.Information);
                    txtTipIDDelete.Text = "";
                    LoadTodayTips();
                    LoadTodaySnapshot();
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

        private void LoadTodaySnapshot()
        {
            try
            {
                string today = DateTime.Today.ToString("yyyy-MM-dd");

                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                // 1. Total tips today (sum of all Tips for today's date)
                double totalTipsToday = 0;
                using (var tipsCmd = conn.CreateCommand())
                {
                    tipsCmd.CommandText = "SELECT COALESCE(SUM(Tips), 0) FROM TipsPay WHERE Date = @date";
                    tipsCmd.Parameters.AddWithValue("@date", today);

                    object result = tipsCmd.ExecuteScalar();
                    if (result != null && result != DBNull.Value)
                        totalTipsToday = Convert.ToDouble(result);
                }
                lblTodayTipsTotal.Text = $"${totalTipsToday:F2}";

                // 2. People worked today (distinct EmployeeID count from Clocks for today)
                long peopleWorkedToday = 0;
                using (var clocksCmd = conn.CreateCommand())
                {
                    clocksCmd.CommandText = "SELECT COUNT(DISTINCT EmployeeID) FROM Clocks WHERE Date = @date";
                    clocksCmd.Parameters.AddWithValue("@date", today);

                    object result = clocksCmd.ExecuteScalar();
                    if (result != null && result != DBNull.Value)
                        peopleWorkedToday = Convert.ToInt64(result);
                }
                lblTodayTipsPeople.Text = peopleWorkedToday.ToString();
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

        private void btnShowEmpRecords_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtEmpHoursQuery.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter an Employee ID or Name to view their records.", "Missing Employee", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                // --- 1. Verify employee exists ---
                string empId = "";
                string empName = "";
                int matchCount = 0;

                using (var findCmd = conn.CreateCommand())
                {
                    findCmd.CommandText = "SELECT EmployeeID, Name FROM Employees WHERE EmployeeID = @keyword OR Name = @keyword COLLATE NOCASE";
                    findCmd.Parameters.AddWithValue("@keyword", keyword);

                    using var reader = findCmd.ExecuteReader();
                    while (reader.Read())
                    {
                        empId = reader.GetString(0);
                        empName = reader.GetString(1);
                        matchCount++;
                    }
                }

                if (matchCount == 0)
                {
                    MessageBox.Show($"No employee found with ID or Name '{keyword}'.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (matchCount > 1)
                {
                    MessageBox.Show($"Found {matchCount} employees matching '{keyword}'. Please use the exact Employee ID.", "Multiple Matches", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

              
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
            SELECT
                c.Date,
                c.ClockID,
                c.ClockedIn,
                c.ClockedOut,
                c.TotalHoursWorked,
                c.TotalCost,
                COALESCE(t.DayTips, 0) AS Tips
            FROM Clocks c
            FULL OUTER JOIN (
                SELECT EmployeeID, Date, SUM(Tips) AS DayTips
                FROM TipsPay
                GROUP BY EmployeeID, Date
            ) t ON t.EmployeeID = c.EmployeeID AND t.Date = c.Date
            WHERE c.EmployeeID = @id
            ORDER BY c.Date DESC, c.ClockID DESC";
                cmd.Parameters.AddWithValue("@id", empId);

                DataTable dt = ReadToDataTable(cmd);
                dgEmpSummary.ItemsSource = dt.DefaultView;

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show($"'{empName}' has no clock records yet.", "No Records", MessageBoxButton.OK, MessageBoxImage.Information);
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

        private void btnGetWeeklyHours_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtEmpHoursQuery.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter an Employee ID or Name to view their weekly hours.", "Missing Employee", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                // --- 1. Verify employee exists ---
                string empId = "";
                string empName = "";
                int matchCount = 0;

                using (var findCmd = conn.CreateCommand())
                {
                    findCmd.CommandText = "SELECT EmployeeID, Name FROM Employees WHERE EmployeeID = @keyword OR Name = @keyword COLLATE NOCASE";
                    findCmd.Parameters.AddWithValue("@keyword", keyword);

                    using var reader = findCmd.ExecuteReader();
                    while (reader.Read())
                    {
                        empId = reader.GetString(0);
                        empName = reader.GetString(1);
                        matchCount++;
                    }
                }

                if (matchCount == 0)
                {
                    MessageBox.Show($"No employee found with ID or Name '{keyword}'.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (matchCount > 1)
                {
                    MessageBox.Show($"Found {matchCount} employees matching '{keyword}'. Please use the exact Employee ID.", "Multiple Matches", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // --- 2. Calculate week ranges (Mon-Sun, current week through today) ---
                DateTime today = DateTime.Today;

                // Days since Monday: 0 if today is Mon, 6 if today is Sun
                int daysSinceMonday = ((int)today.DayOfWeek + 6) % 7;
                DateTime currentWeekStart = today.AddDays(-daysSinceMonday);  // this Monday
                DateTime lastWeekStart = currentWeekStart.AddDays(-7);     // previous Monday
                DateTime previousWeekStart = currentWeekStart.AddDays(-14);    // Monday before that

                DateTime lastWeekEnd = currentWeekStart.AddDays(-1);   // last Sunday
                DateTime previousWeekEnd = lastWeekStart.AddDays(-1);      // Sunday before that

                // --- 3. Sum hours per week range ---
                double currentWeekHours = SumHoursForRange(conn, empId, currentWeekStart, today);
                double lastWeekHours = SumHoursForRange(conn, empId, lastWeekStart, lastWeekEnd);
                double previousWeekHours = SumHoursForRange(conn, empId, previousWeekStart, previousWeekEnd);

                lblCurrentWeekHours.Text = $"{currentWeekHours:F1} hrs";
                lblLastWeekHours.Text = $"{lastWeekHours:F1} hrs";
                lblPreviousWeekHours.Text = $"{previousWeekHours:F1} hrs";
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

        private double SumHoursForRange(SqliteConnection conn, string empId, DateTime startDate, DateTime endDate)
        {
            string startIso = startDate.ToString("yyyy-MM-dd");
            string endIso = endDate.ToString("yyyy-MM-dd");

            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT COALESCE(SUM(TotalHoursWorked), 0)
                        FROM Clocks
                        WHERE EmployeeID = @id
                          AND Date BETWEEN @start AND @end";
            cmd.Parameters.AddWithValue("@id", empId);
            cmd.Parameters.AddWithValue("@start", startIso);
            cmd.Parameters.AddWithValue("@end", endIso);

            object result = cmd.ExecuteScalar();
            return (result == null || result == DBNull.Value) ? 0 : Convert.ToDouble(result);
        }
    }
}
