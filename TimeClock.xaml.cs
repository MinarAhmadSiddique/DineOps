using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.Intrinsics.X86;
using System.Security.Policy;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Navigation;
using System.Windows.Shapes;
using static System.Net.Mime.MediaTypeNames;
using static System.Runtime.InteropServices.JavaScript.JSType;


namespace DineOps
{
    /// <summary>
    /// Interaction logic for TimeClock.xaml
    /// </summary>
    public partial class TimeClock : UserControl
    {
        public TimeClock()
        {
            InitializeComponent();
            this.IsVisibleChanged += TimeClock_IsVisibleChanged;
        }

        private void TimeClock_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (this.IsVisible)
            {
                LoadTodayBoards();
                LoadAllClocks();
            }
        }

        private void LoadTodayBoards()
        {
            try
            {
                string today = DateTime.Today.DayOfWeek.ToString();
                string todayDate = DateTime.Today.ToString("yyyy-MM-dd");

                using var conn = DatabaseHelper.CreateConnection();

                var clockedInIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                using (var idCmd = conn.CreateCommand())
                {
                    idCmd.CommandText = "SELECT DISTINCT EmployeeID FROM Clocks WHERE Date = @date";
                    idCmd.Parameters.AddWithValue("@date", todayDate);

                    using var idReader = idCmd.ExecuteReader();
                    while (idReader.Read())
                    {
                        if (!idReader.IsDBNull(0))
                        {
                            clockedInIds.Add(idReader.GetString(0));
                        }
                    }
                }

                DataTable expectedTable = new DataTable();
                expectedTable.Columns.Add("EmployeeID");
                expectedTable.Columns.Add("Name");
                expectedTable.Columns.Add("Shift");
                expectedTable.Columns.Add("StartTime");
                expectedTable.Columns.Add("EndTime");
                expectedTable.Columns.Add("Station");

                using (var schedCmd = conn.CreateCommand())
                {
                    schedCmd.CommandText = $@"
                SELECT EmployeeID, Name, Shift, {today} AS DayValue
                FROM Schedules
                WHERE {today} IS NOT NULL
                  AND TRIM({today}) <> ''
                  AND UPPER(TRIM({today})) <> 'OFF'";


                    using var reader = schedCmd.ExecuteReader();


                    while (reader.Read())
                    {
                        string empId = reader.IsDBNull(0) ? "" : reader.GetString(0);
                        string empName = reader.IsDBNull(1) ? "" : reader.GetString(1);
                        string shift = reader.IsDBNull(2) ? "" : reader.GetString(2);
                        string dayValue = reader.IsDBNull(3) ? "" : reader.GetString(3);

                        // Already clocked in → belongs on the other board, skip here
                        if (clockedInIds.Contains(empId)) continue;

                        // Unpack "9:00 AM-5:00 PM | 30m | Bar" into start/end/station
                        ParseDayValue(dayValue, out string start, out string end, out string station);

                        DataRow row = expectedTable.NewRow();

                        row["EmployeeID"] = empId;
                        row["Name"] = empName;
                        row["Shift"] = shift;
                        row["StartTime"] = start;
                        row["EndTime"] = end;
                        row["Station"] = station;
                        expectedTable.Rows.Add(row);
                    }
                }

                dgExpectedToday.ItemsSource = expectedTable.DefaultView;

                using (var clockCmd = conn.CreateCommand())
                {
                    clockCmd.CommandText = "SELECT * FROM Clocks WHERE Date = @date ORDER BY ClockID DESC";
                    clockCmd.Parameters.AddWithValue("@date", todayDate);

                    DataTable clockTable = ReadToDataTable(clockCmd);
                    dgClockedInToday.ItemsSource = clockTable.DefaultView;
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

        private void ParseDayValue(string dayValue, out string start, out string end, out string station)
        {
            start = "";
            end = "";
            station = "";

            if (string.IsNullOrWhiteSpace(dayValue) || dayValue.Equals("OFF", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string[] segments = dayValue.Split(new[] { "|" }, StringSplitOptions.None);
            string timeRange = segments[0].Trim();

            // Find separator: any dash-like character (-, –, —) between two non-space chars
            int dashIndex = -1;
            for (int i = 1; i < timeRange.Length - 1; i++)
            {
                char c = timeRange[i];
                if ((c == '-' || c == '\u2013' || c == '\u2014') &&
                    !char.IsWhiteSpace(timeRange[i - 1]) &&
                    !char.IsWhiteSpace(timeRange[i + 1]))
                {
                    dashIndex = i;
                    break;
                }
            }

            if (dashIndex > 0)
            {
                start = timeRange.Substring(0, dashIndex).Trim();
                end = timeRange.Substring(dashIndex + 1).Trim();
            }
            else
            {
                start = timeRange;
            }

            for (int i = 1; i < segments.Length; i++)
            {
                string seg = segments[i].Trim();
                if (string.IsNullOrEmpty(seg))
                {
                    continue;
                }
                if (seg.EndsWith("m", StringComparison.OrdinalIgnoreCase) && int.TryParse(seg.Substring(0, seg.Length - 1), out _))
                {
                    continue;
                }
                station = seg;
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

        private void btnClockIn_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtClockEmp.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter an Employee ID or Name to clock in.", "Missing Employee", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = DatabaseHelper.CreateConnection();

                string empId = "";
                string empName = "";
                string empStatus = "";
                int matchCount = 0;

                using(var findCmd = conn.CreateCommand())
                {
                    findCmd.CommandText = "SELECT EmployeeID,Name,Status FROM Employees WHERE EmployeeID=@keyword OR Name=@keyword COLLATE NOCASE";
                    findCmd.Parameters.AddWithValue("@keyword", keyword);

                    using var reader = findCmd.ExecuteReader();
                    while (reader.Read())
                    {
                        empId = reader.GetString(0);
                        empName = reader.GetString(1);
                        empStatus = reader.IsDBNull(2) ? "" : reader.GetString(2);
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

                if (empStatus.Equals("Terminated", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show($"'{empName}' is marked as Terminated and cannot clock in.\n\nReactivate the employee in the Employees module first.", "Cannot Clock In", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string today = DateTime.Today.ToString("yyyy-MM-dd");


                using (var openCheck = conn.CreateCommand())
                {
                    openCheck.CommandText = @"SELECT ClockID, ClockedIn FROM Clocks
                                      WHERE EmployeeID = @id AND Date = @date
                                        AND (ClockedOut IS NULL OR ClockedOut = '')";
                    openCheck.Parameters.AddWithValue("@id", empId);
                    openCheck.Parameters.AddWithValue("@date", today);

                    using var reader = openCheck.ExecuteReader();
                    if (reader.Read())
                    {
                        string openSince = reader.IsDBNull(1) ? "" : reader.GetString(1);
                        MessageBox.Show(
                            $"'{empName}' is already clocked in (since {openSince}).\n\nUse Clock Out to end the current shift before starting a new one.",
                            "Already Clocked In", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }

                string clockInTime = DateTime.Now.ToString("HH:mm");

                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"INSERT INTO Clocks (EmployeeID, Name, ClockedIn, Date)
                            VALUES (@id, @name, @in, @date)";
                cmd.Parameters.AddWithValue("@id", empId);
                cmd.Parameters.AddWithValue("@name", empName);
                cmd.Parameters.AddWithValue("@in", clockInTime);
                cmd.Parameters.AddWithValue("@date", today);

                cmd.ExecuteNonQuery();

                MessageBox.Show($"'{empName}' clocked in at {clockInTime}.", "Clocked In", MessageBoxButton.OK, MessageBoxImage.Information);

                txtClockEmp.Text = "";
                LoadTodayBoards();
                LoadAllClocks();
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

        private void btnClockOut_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtClockEmp.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter an Employee ID or Name to clock out.", "Missing Employee", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                // --- 1. Verify employee exists + get their hourly rate ---
                string empId = "";
                string empName = "";
                double hourlyRate = 0;
                int matchCount = 0;

                using (var findCmd = conn.CreateCommand())
                {
                    findCmd.CommandText = "SELECT EmployeeID, Name, HourlyRate FROM Employees WHERE EmployeeID = @keyword OR Name = @keyword COLLATE NOCASE";
                    findCmd.Parameters.AddWithValue("@keyword", keyword);

                    using var reader = findCmd.ExecuteReader();
                    while (reader.Read())
                    {
                        empId = reader.GetString(0);
                        empName = reader.GetString(1);
                        hourlyRate = reader.IsDBNull(2) ? 0 : reader.GetDouble(2);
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

                // --- 2. Find the open clock-in for today ---
                string today = DateTime.Today.ToString("yyyy-MM-dd");

                int clockId = 0;
                string clockInTime = "";

                using (var openCmd = conn.CreateCommand())
                {
                    openCmd.CommandText = @"SELECT ClockID, ClockedIn FROM Clocks
                                    WHERE EmployeeID = @id AND Date = @date
                                      AND (ClockedOut IS NULL OR ClockedOut = '')
                                    ORDER BY ClockID DESC LIMIT 1";
                    openCmd.Parameters.AddWithValue("@id", empId);
                    openCmd.Parameters.AddWithValue("@date", today);

                    using var reader = openCmd.ExecuteReader();
                    if (!reader.Read())
                    {
                        MessageBox.Show($"'{empName}' is not currently clocked in today.\n\nUse Clock In to start a shift first.",
                            "Not Clocked In", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    clockId = reader.GetInt32(0);
                    clockInTime = reader.IsDBNull(1) ? "" : reader.GetString(1);
                }

                // --- 3. Compute hours worked ---
                if (!DateTime.TryParseExact(clockInTime, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime startDt))
                {
                    MessageBox.Show($"The stored clock-in time '{clockInTime}' is invalid. Please update the record manually.",
                        "Invalid Clock-In", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                DateTime endDt = DateTime.Now;
                string clockOutTime = endDt.ToString("HH:mm");

                // Anchor both times to today's date for the math; handle overnight shifts (closed past midnight)
                DateTime startToday = DateTime.Today.Add(startDt.TimeOfDay);
                DateTime endNow = DateTime.Now;
                if (endNow < startToday) endNow = endNow.AddDays(1); // shouldn't happen, defense in depth

                double hoursWorked = Math.Round((endNow - startToday).TotalHours, 2);

                if (hoursWorked <= 0)
                {
                    MessageBox.Show("Clock-out time must be after clock-in time.", "Invalid Duration", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Sanity check: a single shift longer than 16 hours is almost certainly a forgotten clock-out
                if (hoursWorked > 16)
                {
                    MessageBoxResult longShift = MessageBox.Show(
                        $"This shift is {hoursWorked:F2} hours long, which is unusually long. Did '{empName}' forget to clock out earlier?\n\nClick Yes to record it anyway, No to cancel and edit the record manually.",
                        "Long Shift Warning", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (longShift != MessageBoxResult.Yes) return;
                }

                double totalCost = Math.Round(hoursWorked * hourlyRate, 2);

                // --- 4. Calculate variance vs scheduled hours for today ---
                double scheduledHoursToday = GetScheduledHoursForToday(conn, empId);
                double varianceHours = Math.Round(hoursWorked - scheduledHoursToday, 2);
                double varianceCost = Math.Round(varianceHours * hourlyRate, 2);

                // --- 5. Confirm before saving ---
                string variancePart = scheduledHoursToday > 0
                    ? $"\nScheduled today: {scheduledHoursToday:F2} hrs\nVariance: {varianceHours:+0.00;-0.00;0.00} hrs (${varianceCost:+0.00;-0.00;0.00})"
                    : "\nNo schedule on file for today.";

                MessageBoxResult confirm = MessageBox.Show(
                    $"Clock out '{empName}' at {clockOutTime}?\n\n" +
                    $"Clocked in: {clockInTime}\n" +
                    $"Hours worked: {hoursWorked:F2}\n" +
                    $"Cost: ${totalCost:F2}" +
                    variancePart,
                    "Confirm Clock Out", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (confirm != MessageBoxResult.Yes) return;

                // --- 6. Write ---
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"UPDATE Clocks SET
                                ClockedOut       = @out,
                                TotalHoursWorked = @hours,
                                TotalCost        = @cost,
                                VarianceHours    = @varHrs,
                                VarianceCost     = @varCost
                            WHERE ClockID = @id";
                cmd.Parameters.AddWithValue("@out", clockOutTime);
                cmd.Parameters.AddWithValue("@hours", hoursWorked);
                cmd.Parameters.AddWithValue("@cost", totalCost);
                cmd.Parameters.AddWithValue("@varHrs", varianceHours);
                cmd.Parameters.AddWithValue("@varCost", varianceCost);
                cmd.Parameters.AddWithValue("@id", clockId);

                cmd.ExecuteNonQuery();

                MessageBox.Show(
                    $"'{empName}' clocked out at {clockOutTime}.\n\n" +
                    $"Hours: {hoursWorked:F2}\n" +
                    $"Cost: ${totalCost:F2}",
                    "Clocked Out", MessageBoxButton.OK, MessageBoxImage.Information);

                txtClockEmp.Text = "";
                LoadTodayBoards();
                LoadAllClocks();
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

        private double GetScheduledHoursForToday(SqliteConnection conn, string empId)
        {
            string today = DateTime.Today.DayOfWeek.ToString();  // "Friday" etc.

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT {today} FROM Schedules WHERE EmployeeID = @id ORDER BY ScheduleID DESC LIMIT 1";
            cmd.Parameters.AddWithValue("@id", empId);

            object result = cmd.ExecuteScalar();
            if (result == null || result == DBNull.Value) return 0;

            string dayValue = result.ToString().Trim();
            if (string.IsNullOrEmpty(dayValue) || dayValue.Equals("OFF", StringComparison.OrdinalIgnoreCase)) return 0;

            // Reuse the same parser logic
            ParseDayValue(dayValue, out string startStr, out string endStr, out string _);
            if (string.IsNullOrEmpty(startStr) || string.IsNullOrEmpty(endStr)) return 0;

            string[] timeFormats = { "h:mm tt", "hh:mm tt", "h:mmtt", "hh:mmtt", "H:mm", "HH:mm", "h tt", "H" };
            if (!DateTime.TryParseExact(startStr, timeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime startTime)) return 0;
            if (!DateTime.TryParseExact(endStr, timeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime endTime)) return 0;

            if (endTime <= startTime) endTime = endTime.AddDays(1);
            double rawHours = (endTime - startTime).TotalHours;

            // Extract break minutes from the original packed string
            int breakMinutes = 0;
            string[] segments = dayValue.Split(new[] { "|" }, StringSplitOptions.None);
            for (int i = 1; i < segments.Length; i++)
            {
                string seg = segments[i].Trim();
                if (seg.EndsWith("m", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(seg.Substring(0, seg.Length - 1), out int mins))
                {
                    breakMinutes = mins;
                    break;
                }
            }

            return Math.Round(rawHours - (breakMinutes / 60.0), 2);
        }

        private void btnClockSearch_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtClockSearch.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter a Clock ID, Employee ID, or Employee Name to search.", "Search", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                using var cmd = conn.CreateCommand();

                if (int.TryParse(keyword, out int clockId))
                {
                    cmd.CommandText = "SELECT * FROM Clocks WHERE ClockID = @id";
                    cmd.Parameters.AddWithValue("@id", clockId);
                }
                else
                {
                    cmd.CommandText = "SELECT * FROM Clocks WHERE EmployeeID = @keyword COLLATE NOCASE OR Name LIKE @nameLike ORDER BY Date DESC, ClockID DESC";
                    cmd.Parameters.AddWithValue("@keyword", keyword);
                    cmd.Parameters.AddWithValue("@nameLike", $"%{keyword}%");
                }

                DataTable dt = ReadToDataTable(cmd);
              

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show($"No clock records found matching '{keyword}'.", "Search", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                dgAllClocks.ItemsSource = dt.DefaultView;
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

        private void btnClockDelete_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtClockSearch.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter a Clock ID to delete.", "Delete", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!int.TryParse(keyword, out int clockId))
                {
                    MessageBox.Show("Please enter a valid numeric Clock ID. Names are not accepted here to prevent accidentally deleting multiple payroll records.",
                        "Invalid Clock ID", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                // Look up the record before deleting so the confirmation can show what's about to be lost
                string empName = "";
                string clockedIn = "";
                string clockedOut = "";
                string date = "";
                double totalCost = 0;
                bool found = false;

                using (var lookup = conn.CreateCommand())
                {
                    lookup.CommandText = "SELECT Name, ClockedIn, ClockedOut, Date, TotalCost FROM Clocks WHERE ClockID = @id";
                    lookup.Parameters.AddWithValue("@id", clockId);

                    using var reader = lookup.ExecuteReader();
                    if (reader.Read())
                    {
                        empName = reader.IsDBNull(0) ? "" : reader.GetString(0);
                        clockedIn = reader.IsDBNull(1) ? "" : reader.GetString(1);
                        clockedOut = reader.IsDBNull(2) ? "(still open)" : reader.GetString(2);
                        date = reader.IsDBNull(3) ? "" : reader.GetString(3);
                        totalCost = reader.IsDBNull(4) ? 0 : reader.GetDouble(4);
                        found = true;
                    }
                }

                if (!found)
                {
                    MessageBox.Show($"No clock record found with ID {clockId}.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                MessageBoxResult confirm = MessageBox.Show(
                    $"Permanently delete this clock record?\n\n" +
                    $"Clock ID: {clockId}\n" +
                    $"Employee: {empName}\n" +
                    $"Date: {date}\n" +
                    $"Clocked In: {clockedIn}\n" +
                    $"Clocked Out: {clockedOut}\n" +
                    $"Total Cost: ${totalCost:F2}\n\n" +
                    "This will affect payroll history and cannot be undone.",
                    "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (confirm != MessageBoxResult.Yes) return;

                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM Clocks WHERE ClockID = @id";
                cmd.Parameters.AddWithValue("@id", clockId);

                int rowsAffected = cmd.ExecuteNonQuery();

                if (rowsAffected == 0)
                {
                    MessageBox.Show($"No clock record found with ID {clockId}.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show($"Clock record {clockId} for '{empName}' has been deleted.", "Deleted", MessageBoxButton.OK, MessageBoxImage.Information);
                    txtClockSearch.Text = "";
                    LoadAllClocks();
                    LoadTodayBoards();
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

        private void btnClockShowAll_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                LoadAllClocks();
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

        private void LoadAllClocks()
        {
            try
            {
                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM Clocks ORDER BY Date DESC, ClockID DESC";

                DataTable dt = ReadToDataTable(cmd);
                dgAllClocks.ItemsSource = dt.DefaultView;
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

        private void btnUpdateClock_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // --- 1. Clock ID is required ---
                string idText = txtUpdClockID.Text.Trim();
                if (string.IsNullOrWhiteSpace(idText))
                {
                    MessageBox.Show("Please enter a Clock ID to update.", "Missing Clock ID", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!int.TryParse(idText, out int clockId))
                {
                    MessageBox.Show("Clock ID must be a number.", "Invalid Clock ID", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string newClockedInInput = txtUpdClockedIn.Text.Trim();
                string newClockedOutInput = txtUpdClockedOut.Text.Trim();

                if (string.IsNullOrEmpty(newClockedInInput) && string.IsNullOrEmpty(newClockedOutInput))
                {
                    MessageBox.Show("Please enter a new Clocked In time and/or Clocked Out time.", "No Changes", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // --- 2. Parse the new time(s) into HH:mm format ---
                string newClockedIn = "";
                string newClockedOut = "";

                if (!string.IsNullOrEmpty(newClockedInInput))
                {
                    if (!TryParseTime(newClockedInInput, out DateTime parsedIn))
                    {
                        MessageBox.Show($"Clocked In time '{newClockedInInput}' is invalid. Use formats like 9:00 AM, 9:00, or 21:00.",
                            "Invalid Time", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    newClockedIn = parsedIn.ToString("HH:mm");
                }

                if (!string.IsNullOrEmpty(newClockedOutInput))
                {
                    if (!TryParseTime(newClockedOutInput, out DateTime parsedOut))
                    {
                        MessageBox.Show($"Clocked Out time '{newClockedOutInput}' is invalid. Use formats like 5:00 PM or 17:00.",
                            "Invalid Time", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    newClockedOut = parsedOut.ToString("HH:mm");
                }

                // --- 3. Look up existing record + employee's hourly rate ---
                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                string empId = "";
                string empName = "";
                string existingIn = "";
                string existingOut = "";
                string recordDate = "";

                using (var lookup = conn.CreateCommand())
                {
                    lookup.CommandText = "SELECT EmployeeID, Name, ClockedIn, ClockedOut, Date FROM Clocks WHERE ClockID = @id";
                    lookup.Parameters.AddWithValue("@id", clockId);

                    using var reader = lookup.ExecuteReader();
                    if (!reader.Read())
                    {
                        MessageBox.Show($"No clock record found with ID {clockId}.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }
                    empId = reader.IsDBNull(0) ? "" : reader.GetString(0);
                    empName = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    existingIn = reader.IsDBNull(2) ? "" : reader.GetString(2);
                    existingOut = reader.IsDBNull(3) ? "" : reader.GetString(3);
                    recordDate = reader.IsDBNull(4) ? "" : reader.GetString(4);
                }

                double hourlyRate = 0;
                using (var rateCmd = conn.CreateCommand())
                {
                    rateCmd.CommandText = "SELECT HourlyRate FROM Employees WHERE EmployeeID = @id";
                    rateCmd.Parameters.AddWithValue("@id", empId);

                    object result = rateCmd.ExecuteScalar();
                    if (result != null && result != DBNull.Value)
                        hourlyRate = Convert.ToDouble(result);
                }

                // --- 4. Apply the changes (blank input means "leave existing value") ---
                string finalIn = string.IsNullOrEmpty(newClockedIn) ? existingIn : newClockedIn;
                string finalOut = string.IsNullOrEmpty(newClockedOut) ? existingOut : newClockedOut;

                // --- 5. Recompute derived columns ---
                double? totalHours = null;
                double? totalCost = null;
                double? varianceHours = null;
                double? varianceCost = null;

                // Need both In and Out present to compute hours; if Out is still blank, leave totals NULL (active shift)
                if (!string.IsNullOrEmpty(finalIn) && !string.IsNullOrEmpty(finalOut))
                {
                    if (!DateTime.TryParseExact(finalIn, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime startDt) ||
                        !DateTime.TryParseExact(finalOut, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime endDt))
                    {
                        MessageBox.Show("The stored times are in an unexpected format and cannot be recomputed.",
                            "Cannot Recalculate", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    // Anchor to a common date; handle overnight shifts
                    DateTime startAnchor = DateTime.Today.Add(startDt.TimeOfDay);
                    DateTime endAnchor = DateTime.Today.Add(endDt.TimeOfDay);
                    if (endAnchor <= startAnchor) endAnchor = endAnchor.AddDays(1);

                    double hours = Math.Round((endAnchor - startAnchor).TotalHours, 2);

                    if (hours <= 0)
                    {
                        MessageBox.Show("Clock-out time must be after clock-in time.", "Invalid Duration", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    if (hours > 16)
                    {
                        MessageBoxResult longShift = MessageBox.Show(
                            $"This shift is {hours:F2} hours long, which is unusually long. Save anyway?",
                            "Long Shift Warning", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                        if (longShift != MessageBoxResult.Yes) return;
                    }

                    totalHours = hours;
                    totalCost = Math.Round(hours * hourlyRate, 2);

                    double scheduledHours = GetScheduledHoursForToday(conn, empId);
                    varianceHours = Math.Round(hours - scheduledHours, 2);
                    varianceCost = Math.Round(varianceHours.Value * hourlyRate, 2);
                }

                // --- 6. Confirm ---
                string totalsLine = totalHours.HasValue
                    ? $"\nTotal Hours: {totalHours:F2}\nTotal Cost: ${totalCost:F2}\nVariance: {varianceHours:+0.00;-0.00;0.00} hrs (${varianceCost:+0.00;-0.00;0.00})"
                    : "\nClock Out is still empty — totals will remain blank.";

                MessageBoxResult confirm = MessageBox.Show(
                    $"Update clock record {clockId} for '{empName}' on {recordDate}?\n\n" +
                    $"Clocked In: {finalIn}\n" +
                    $"Clocked Out: {(string.IsNullOrEmpty(finalOut) ? "(still open)" : finalOut)}" +
                    totalsLine,
                    "Confirm Update", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (confirm != MessageBoxResult.Yes) return;

                // --- 7. Write ---
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"UPDATE Clocks SET
                                ClockedIn        = @in,
                                ClockedOut       = @out,
                                TotalHoursWorked = @hours,
                                TotalCost        = @cost,
                                VarianceHours    = @varHrs,
                                VarianceCost     = @varCost
                            WHERE ClockID = @id";

                cmd.Parameters.AddWithValue("@in", string.IsNullOrEmpty(finalIn) ? (object)DBNull.Value : finalIn);
                cmd.Parameters.AddWithValue("@out", string.IsNullOrEmpty(finalOut) ? (object)DBNull.Value : finalOut);
                cmd.Parameters.AddWithValue("@hours", totalHours.HasValue ? (object)totalHours.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@cost", totalCost.HasValue ? (object)totalCost.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@varHrs", varianceHours.HasValue ? (object)varianceHours.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@varCost", varianceCost.HasValue ? (object)varianceCost.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@id", clockId);

                int rowsAffected = cmd.ExecuteNonQuery();

                if (rowsAffected == 0)
                {
                    MessageBox.Show($"No clock record found with ID {clockId}.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                MessageBox.Show($"Clock record {clockId} updated.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);

                txtUpdClockID.Text = "";
                txtUpdClockedIn.Text = "";
                txtUpdClockedOut.Text = "";

                LoadAllClocks();
                LoadTodayBoards();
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

        // Same time parser used in Save Schedule. Add this if it's not already in TimeClock.xaml.cs
        private bool TryParseTime(string input, out DateTime time)
        {
            string[] formats = { "h:mm tt", "hh:mm tt", "h:mmtt", "hh:mmtt", "H:mm", "HH:mm", "h tt", "H" };
            return DateTime.TryParseExact(input, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
        }
    }
}
