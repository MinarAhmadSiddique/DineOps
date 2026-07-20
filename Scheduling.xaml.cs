using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Runtime.ConstrainedExecution;
using System.Runtime.Intrinsics.X86;
using System.Security.Cryptography;
using System.Security.Policy;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Xml.Linq;
using static System.Net.Mime.MediaTypeNames;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace DineOps
{
    /// <summary>
    /// Interaction logic for Scheduling.xaml
    /// </summary>
    public partial class Scheduling : UserControl
    {
        public Scheduling()
        {
            InitializeComponent();
            this.IsVisibleChanged += Scheduling_IsVisibleChanged;
        }

        private void Scheduling_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (this.IsVisible)
            {
                LoadAllSchedules();
            }
        }

        private void btnSchedFind_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtSchedEmpSearch.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter an Employee ID or Name to find","Search",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return;
                }

                using var conn = DatabaseHelper.CreateConnection();

                using var cmd = conn.CreateCommand();

                cmd.CommandText = "SELECT EmployeeID,Name,Role,HourlyRate,Status FROM Employees WHERE EmployeeID=@keyword OR Name=@keyword COLLATE NOCASE";
                cmd.Parameters.AddWithValue("@keyword", keyword);

                string empId = "";
                string empName = "";
                string role = "";
                double hourlyRate = 0;
                string status = "";
                int matchCount = 0;

                using(var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        empId = reader.GetString(0);
                        empName = reader.GetString(1);
                        role = reader.IsDBNull(2) ? "" : reader.GetString(2);
                        hourlyRate = reader.IsDBNull(3) ? 0 : reader.GetDouble(3);
                        status = reader.IsDBNull(4) ? "" : reader.GetString(4);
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
                    MessageBox.Show($"Found {matchCount} employees matching '{keyword}'. Please use the exact Employee ID instead.", "Multiple Matches", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (status.Equals("Terminated", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show($"'{empName}' is marked as Terminated and cannot be scheduled.\n\nReactivate the employee in the Employees module before scheduling.", "Cannot Schedule", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }


                string roleLine = string.IsNullOrEmpty(role) ? "Role: (not set)" : $"Role: {role}";
                string statusLine = string.IsNullOrEmpty(status) ? "Status: (not set)" : $"Status: {status}";
                string hourlyRateLine = hourlyRate > 0 ? $"Hourly Rate: ${hourlyRate:F2}" : "Hourly Rate: (not set — total cost will be $0)";

                MessageBox.Show(
                    $"Employee found:\n\n" +
                    $"ID: {empId}\n" +
                    $"Name: {empName}\n" +
                    $"{roleLine}\n" +
                    $"{statusLine}\n" +
                    $"{hourlyRateLine}\n\n" +
                    "You can now enter their weekly schedule below.",
                    "Employee Found", MessageBoxButton.OK, MessageBoxImage.Information);

              
                txtSchedEmpSearch.Text = empId;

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

        private void btnSaveSchedule_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtSchedEmpSearch.Text.Trim();
                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter an Employee ID or Name first.","Missing Employee",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return;
                }

                using var conn = DatabaseHelper.CreateConnection();

                string empId = "";
                string empName = "";
                double hourlyRate = 0;
                string empStatus = "";
                int matchCount = 0;

                using(var findCmd = conn.CreateCommand())
                {
                    findCmd.CommandText = "SELECT EmployeeID,Name,HourlyRate,Status FROM Employees WHERE EmployeeID=@keyword OR Name=@keyword COLLATE NOCASE";
                    findCmd.Parameters.AddWithValue("@keyword", keyword);

                    using var reader = findCmd.ExecuteReader();
                    while (reader.Read())
                    {
                        empId = reader.GetString(0);
                        empName = reader.GetString(1);
                        hourlyRate = reader.IsDBNull(2) ? 0 : reader.GetDouble(2);
                        empStatus = reader.IsDBNull(3) ? "" : reader.GetString(3);
                        matchCount++;
                    }
                }

                if (matchCount == 0)
                {
                    MessageBox.Show($"No employee found with ID or Name '{keyword}'.","Not Found",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return;
                }

                if(matchCount > 1)
                {
                    MessageBox.Show($"Found {matchCount} employees matching '{keyword}'. Please use the exact Employee ID.","Multiple Matches",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return;
                }

                if (empStatus.Equals("Terminated", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show($"'{empName}' is marked as Terminated and cannot be scheduled.", "Cannot Schedule", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!TryBuildDay("Saturday", txtStartSa.Text, txtEndSa.Text, txtBreakSa.Text, txtStationSa.Text, out string saValue, out double saHours)) return;
                if (!TryBuildDay("Sunday", txtStartSu.Text, txtEndSu.Text, txtBreakSu.Text, txtStationSu.Text, out string suValue, out double suHours)) return;
                if (!TryBuildDay("Monday", txtStartMo.Text, txtEndMo.Text, txtBreakMo.Text, txtStationMo.Text, out string moValue, out double moHours)) return;
                if (!TryBuildDay("Tuesday", txtStartTu.Text, txtEndTu.Text, txtBreakTu.Text, txtStationTu.Text, out string tuValue, out double tuHours)) return;
                if (!TryBuildDay("Wednesday", txtStartWe.Text, txtEndWe.Text, txtBreakWe.Text, txtStationWe.Text, out string weValue, out double weHours)) return;
                if (!TryBuildDay("Thursday", txtStartTh.Text, txtEndTh.Text, txtBreakTh.Text, txtStationTh.Text, out string thValue, out double thHours)) return;
                if (!TryBuildDay("Friday", txtStartFr.Text, txtEndFr.Text, txtBreakFr.Text, txtStationFr.Text, out string frValue, out double frHours)) return;

                double totalHours = saHours + suHours + moHours + tuHours + weHours + thHours + frHours;

                if (totalHours == 0)
                {
                    MessageBox.Show("Please enter at least one working day for this schedule.", "No Shifts", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if(totalHours > 40)
                {
                    MessageBoxResult otConfirm = MessageBox.Show($"This schedule totals {totalHours:F1} hours, which exceeds 40 hours per week. Continue saving","Overtime Warning",MessageBoxButton.YesNo,MessageBoxImage.Warning);
                    if (otConfirm != MessageBoxResult.Yes)
                    {
                        return;
                    }
                }

                double totalCost = Math.Round(totalHours * hourlyRate, 2);

                using(var dupcheck = conn.CreateCommand())
                {
                    dupcheck.CommandText = "SELECT COUNT(*) FROM Schedules WHERE EmployeeID = @id";
                    dupcheck.Parameters.AddWithValue("@id", empId);
                    long existing = (long)dupcheck.ExecuteScalar();

                    if(existing > 0)
                    {
                        MessageBoxResult dupConfirm = MessageBox.Show(
                    $"'{empName}' already has {existing} schedule(s) on file. Add this as an additional schedule?",
                    "Existing Schedule", MessageBoxButton.YesNo, MessageBoxImage.Question);
                        if (dupConfirm != MessageBoxResult.Yes) return;
                    }
                }

                using var cmd = conn.CreateCommand();

                cmd.CommandText = @"INSERT INTO Schedules(EmployeeID, Name, Shift, Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday, TotalHours, TotalCost)
                                    VALUES(@id, @name, @shift, @mon, @tue, @wed, @thu, @fri, @sat, @sun, @totalHours, @totalCost)";

                cmd.Parameters.AddWithValue("@id", empId);
                cmd.Parameters.AddWithValue("@name", empName);
                cmd.Parameters.AddWithValue("@shift", DBNull.Value); // Shift field is on Update form, not Add
                cmd.Parameters.AddWithValue("@mon", moValue);
                cmd.Parameters.AddWithValue("@tue", tuValue);
                cmd.Parameters.AddWithValue("@wed", weValue);
                cmd.Parameters.AddWithValue("@thu", thValue);
                cmd.Parameters.AddWithValue("@fri", frValue);
                cmd.Parameters.AddWithValue("@sat", saValue);
                cmd.Parameters.AddWithValue("@sun", suValue);
                cmd.Parameters.AddWithValue("@totalHours", totalHours);
                cmd.Parameters.AddWithValue("@totalCost", totalCost);

                cmd.ExecuteNonQuery();

                MessageBox.Show(
        $"Schedule saved for '{empName}'.\n\nTotal hours: {totalHours:F1}\nTotal cost: ${totalCost:F2}",
        "Success", MessageBoxButton.OK, MessageBoxImage.Information);

                txtSchedEmpSearch.Text = "";
                ClearScheduleForm();
                LoadAllSchedules();
                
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

        private bool TryBuildDay(string dayName, string startInput,string endInput,string breakInput,string stationInput,out string dayValue,out double hours)
        {
            dayValue = "";
            hours = 0;

            string start = startInput.Trim();
            string end = endInput.Trim();
            string brk = breakInput.Trim();
            string station = stationInput.Trim();

            bool anyFilled = !string.IsNullOrEmpty(start) || !string.IsNullOrEmpty(end) || !string.IsNullOrEmpty(brk) || !string.IsNullOrEmpty(station);

            if (!anyFilled)
            {
                dayValue = "OFF";
                return true;
            }

            if(string.IsNullOrEmpty(start) || string.IsNullOrEmpty(end))
            {
                MessageBox.Show($"{dayName}: please enter both Start Time and End Time, or leave the entire day blank for OFF.","Incomplete Schedule",MessageBoxButton.OK,MessageBoxImage.Warning);
                return false;
            }

            if(!TryParseTime(start,out DateTime startTime))
            {
                MessageBox.Show($"{dayName}: Start Time '{start}' is not valid. Use formats like 9:00 AM, 9:00 or 21:00.","Invalid Time",MessageBoxButton.OK,MessageBoxImage.Warning);
                return false;
            }

            if(!TryParseTime(end, out DateTime endTime))
            {
                MessageBox.Show($"{dayName}: End Time '{end}' is not valid. Use formats like 5:00 PM, 17:00.","Invalid Time",MessageBoxButton.OK,MessageBoxImage.Warning);
                return false;
            }

            if (endTime <= startTime) endTime = endTime.AddDays(1);

            double rawHours = (endTime - startTime).TotalHours;

            int brealMinutes = 0;

            if (!string.IsNullOrEmpty(brk))
            {
                if(!int.TryParse(brk, out brealMinutes) || brealMinutes < 0 || brealMinutes > 480)
                {
                    MessageBox.Show($"{dayName}: Break must be a number of minutes between 0 and 480.","Invalid Break",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return false;
                }
            }

            hours = Math.Round(rawHours-(brealMinutes/60.0),2);

            if(hours <= 0)
            {
                MessageBox.Show($"{dayName}: shift duration is zero or negative after subtracting break.","Invalid Shift",MessageBoxButton.OK,MessageBoxImage.Warning);
                return false;
            }

            if(station.Length > 30)
            {
                MessageBox.Show($"{dayName}: Station name cannot exceed 30 charecters.","Invalid Station",MessageBoxButton.OK,MessageBoxImage.Warning);
                return false;
            }

            string startFmt = startTime.ToString("h:mm tt",CultureInfo.InvariantCulture);
            string endFmt = endTime.ToString("h:mm tt",CultureInfo.InvariantCulture);

            dayValue = $"{startFmt}-{endFmt}";
            if (brealMinutes > 0) dayValue += $" | {brealMinutes}m";
            if (!string.IsNullOrEmpty(station)) dayValue += $" | {station}";

            return true;
        }

        private bool TryParseTime(string input,out DateTime time)
        {
            string[] formats = { "h:mm tt","hh:mm tt","h:mmtt","hh:mmtt","H:mm","HH:mm","h tt","H" };
            return DateTime.TryParseExact(input, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
        }

        private void ClearScheduleForm()
        {
            txtStartSa.Text = ""; txtEndSa.Text = ""; txtBreakSa.Text = ""; txtStationSa.Text = "";
            txtStartSu.Text = ""; txtEndSu.Text = ""; txtBreakSu.Text = ""; txtStationSu.Text = "";
            txtStartMo.Text = ""; txtEndMo.Text = ""; txtBreakMo.Text = ""; txtStationMo.Text = "";
            txtStartTu.Text = ""; txtEndTu.Text = ""; txtBreakTu.Text = ""; txtStationTu.Text = "";
            txtStartWe.Text = ""; txtEndWe.Text = ""; txtBreakWe.Text = ""; txtStationWe.Text = "";
            txtStartTh.Text = ""; txtEndTh.Text = ""; txtBreakTh.Text = ""; txtStationTh.Text = "";
            txtStartFr.Text = ""; txtEndFr.Text = ""; txtBreakFr.Text = ""; txtStationFr.Text = "";
        }

        private void btnSchedSearch_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtSchedSearchID.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter a Schedule ID, Employee ID, or Employee Name to search.", "Search", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = DatabaseHelper.CreateConnection();

                using var cmd = conn.CreateCommand();

                if(int.TryParse(keyword,out int schedId))
                {
                    cmd.CommandText = "SELECT * FROM Schedules WHERE ScheduleID=@id";
                    cmd.Parameters.AddWithValue("@id",schedId);
                }
                else
                {
                    cmd.CommandText = "SELECT * FROM Schedules WHERE EmployeeID = @keyword COLLATE NOCASE OR Name LIKE @nameLike ORDER BY ScheduleID DESC";
                    cmd.Parameters.AddWithValue("@keyword",keyword);
                    cmd.Parameters.AddWithValue("@nameLike", $"%{keyword}%");
                }

                DataTable dt = ReadToDataTable(cmd);
              

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show($"No schedules found matching '{keyword}'.", "Search", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                dgSchedules.ItemsSource = dt.DefaultView;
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

        private void btnSchedDelete_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtSchedSearchID.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter a Schedule ID, Employee ID, or Employee Name to delete.", "Delete", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                string confirmMessage;
                if (int.TryParse(keyword, out int _))
                {
                    confirmMessage = $"Are you sure you want to delete Schedule ID {keyword}?";
                }
                else
                {
                    confirmMessage = $"Are you sure you want to delete ALL schedules matching '{keyword}'?\n\nThis may delete multiple records.";
                }

                MessageBoxResult confirm = MessageBox.Show(confirmMessage, "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (confirm != MessageBoxResult.Yes) return;

                using var conn = DatabaseHelper.CreateConnection();

                using var cmd = conn.CreateCommand();

                if (int.TryParse(keyword, out int schedId))
                {
                    cmd.CommandText = "DELETE FROM Schedules WHERE ScheduleID = @id";
                    cmd.Parameters.AddWithValue("@id", schedId);
                }
                else
                {
                    cmd.CommandText = "DELETE FROM Schedules WHERE EmployeeID = @keyword COLLATE NOCASE OR Name = @keyword COLLATE NOCASE";
                    cmd.Parameters.AddWithValue("@keyword", keyword);
                }

                int rowsAffected = cmd.ExecuteNonQuery();

                if (rowsAffected == 0)
                {
                    MessageBox.Show($"No schedules found matching '{keyword}'.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show($"Successfully deleted {rowsAffected} schedule(s).", "Deleted", MessageBoxButton.OK, MessageBoxImage.Information);
                    txtSchedSearchID.Text = "";
                    LoadAllSchedules();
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

        private void btnSchedShowAll_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                LoadAllSchedules();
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

        private void LoadAllSchedules()
        {
            using var conn = DatabaseHelper.CreateConnection();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT * FROM Schedules ORDER BY ScheduleID DESC";

            DataTable dt = ReadToDataTable(cmd);
            dgSchedules.ItemsSource = dt.DefaultView;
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

        private void btnUpdSchedFind_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string keyword = txtUpdSchedID.Text.Trim();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    MessageBox.Show("Please enter a Schedule ID, Employee ID, or Employee Name to find.", "Search", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = DatabaseHelper.CreateConnection();

                using var cmd = conn.CreateCommand();

                if (int.TryParse(keyword, out int schedId))
                {
                    cmd.CommandText = "SELECT * FROM Schedules WHERE ScheduleID = @id";
                    cmd.Parameters.AddWithValue("@id", schedId);
                }
                else
                {
                    cmd.CommandText = "SELECT * FROM Schedules WHERE EmployeeID = @keyword COLLATE NOCASE OR Name = @keyword COLLATE NOCASE ORDER BY ScheduleID DESC";
                    cmd.Parameters.AddWithValue("@keyword", keyword);
                }

                DataTable dt = ReadToDataTable(cmd);

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show($"No schedule found matching '{keyword}'.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                dgSchedules.ItemsSource = dt.DefaultView;

                if (dt.Rows.Count > 1)
                {
                    MessageBox.Show($"Found {dt.Rows.Count} schedules matching '{keyword}'. Please enter the exact Schedule ID to load one for editing.", "Multiple Matches", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                DataRow row = dt.Rows[0];

                txtUpdSchedID.Text = row["ScheduleID"].ToString();
                txtUpdShift.Text = row["Shift"].ToString();

                UnpackDayValue(row["Saturday"].ToString(), txtUpdStartSa, txtUpdEndSa, txtUpdBreakSa, txtUpdStationSa);
                UnpackDayValue(row["Sunday"].ToString(), txtUpdStartSu, txtUpdEndSu, txtUpdBreakSu, txtUpdStationSu);
                UnpackDayValue(row["Monday"].ToString(), txtUpdStartMo, txtUpdEndMo, txtUpdBreakMo, txtUpdStationMo);
                UnpackDayValue(row["Tuesday"].ToString(), txtUpdStartTu, txtUpdEndTu, txtUpdBreakTu, txtUpdStationTu);
                UnpackDayValue(row["Wednesday"].ToString(), txtUpdStartWe, txtUpdEndWe, txtUpdBreakWe, txtUpdStationWe);
                UnpackDayValue(row["Thursday"].ToString(), txtUpdStartTh, txtUpdEndTh, txtUpdBreakTh, txtUpdStationTh);
                UnpackDayValue(row["Friday"].ToString(), txtUpdStartFr, txtUpdEndFr, txtUpdBreakFr, txtUpdStationFr);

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

        private void UnpackDayValue(string dayValue,TextBox startBox,TextBox endBox, TextBox breakBox, TextBox stationBox)
        {
            startBox.Text = "";
            endBox.Text = "";
            breakBox.Text = "";
            stationBox.Text = "";

            if(string.IsNullOrWhiteSpace(dayValue) || dayValue.Equals("OFF", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string[] segments = dayValue.Split(new[] { "|" }, StringSplitOptions.None);

            string timeRange = segments[0].Trim();
            int dashIndex = FindTimeRangeSeparator(timeRange);

            if (dashIndex > 0)
            {
                startBox.Text = timeRange.Substring(0, dashIndex).Trim();
                endBox.Text = timeRange.Substring(dashIndex + 1).Trim();
            }
            else
            {
                // Couldn't find a clean separator — dump the whole thing into Start so the user can fix it
                startBox.Text = timeRange;
            }

            for (int i = 1; i < segments.Length; i++)
            {
                string seg = segments[i].Trim();
                if (string.IsNullOrEmpty(seg)) continue;

                // Break is digits ending in "m" (e.g., "30m")
                if (seg.EndsWith("m", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(seg.Substring(0, seg.Length - 1), out int minutes))
                {
                    breakBox.Text = minutes.ToString();
                }
                else
                {
                    stationBox.Text = seg;
                }
            }
        }

        private int FindTimeRangeSeparator(string timeRange)
        {
            for (int i = 1; i < timeRange.Length - 1; i++)
            {
                char c = timeRange[i];
                if ((c == '-' || c == '\u2013' || c == '\u2014') &&
                    !char.IsWhiteSpace(timeRange[i - 1]) &&
                    !char.IsWhiteSpace(timeRange[i + 1]))
                {
                    return i;
                }
            }
            return -1;
        }

        private void btnUpdateSchedule_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string idText = txtUpdSchedID.Text.Trim();

                if (string.IsNullOrWhiteSpace(idText))
                {
                    MessageBox.Show("Please enter a Schedule ID. Use Find first to load an existing schedule.", "Missing Schedule ID", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!int.TryParse(idText, out int schedId))
                {
                    MessageBox.Show("Schedule ID must be a number.", "Invalid Schedule ID", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using var conn = DatabaseHelper.CreateConnection();

                string empId = "";
                string empName = "";
                double hourlyRate = 0;
                string empStatus = "";

                using (var lookup = conn.CreateCommand())
                {
                    lookup.CommandText = @"
                SELECT s.EmployeeID, e.Name, e.HourlyRate, e.Status
                FROM Schedules s
                LEFT JOIN Employees e ON s.EmployeeID = e.EmployeeID
                WHERE s.ScheduleID = @id";
                    lookup.Parameters.AddWithValue("@id", schedId);

                    using var reader = lookup.ExecuteReader();
                    if (!reader.Read())
                    {
                        MessageBox.Show($"No schedule found with ID {schedId}.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    empId = reader.IsDBNull(0) ? "" : reader.GetString(0);
                    empName = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    hourlyRate = reader.IsDBNull(2) ? 0 : reader.GetDouble(2);
                    empStatus = reader.IsDBNull(3) ? "" : reader.GetString(3);
                }

                if (string.IsNullOrEmpty(empName))
                {
                    MessageBox.Show($"Schedule {schedId} references Employee ID '{empId}' which no longer exists.\n\nDelete this orphaned schedule or restore the employee record.", "Orphaned Schedule", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (empStatus.Equals("Terminated", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show($"'{empName}' is marked as Terminated and cannot be scheduled.\n\nReactivate the employee in the Employees module before updating this schedule.", "Cannot Update", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!TryBuildDay("Saturday", txtUpdStartSa.Text, txtUpdEndSa.Text, txtUpdBreakSa.Text, txtUpdStationSa.Text, out string saValue, out double saHours)) return;
                if (!TryBuildDay("Sunday", txtUpdStartSu.Text, txtUpdEndSu.Text, txtUpdBreakSu.Text, txtUpdStationSu.Text, out string suValue, out double suHours)) return;
                if (!TryBuildDay("Monday", txtUpdStartMo.Text, txtUpdEndMo.Text, txtUpdBreakMo.Text, txtUpdStationMo.Text, out string moValue, out double moHours)) return;
                if (!TryBuildDay("Tuesday", txtUpdStartTu.Text, txtUpdEndTu.Text, txtUpdBreakTu.Text, txtUpdStationTu.Text, out string tuValue, out double tuHours)) return;
                if (!TryBuildDay("Wednesday", txtUpdStartWe.Text, txtUpdEndWe.Text, txtUpdBreakWe.Text, txtUpdStationWe.Text, out string weValue, out double weHours)) return;
                if (!TryBuildDay("Thursday", txtUpdStartTh.Text, txtUpdEndTh.Text, txtUpdBreakTh.Text, txtUpdStationTh.Text, out string thValue, out double thHours)) return;
                if (!TryBuildDay("Friday", txtUpdStartFr.Text, txtUpdEndFr.Text, txtUpdBreakFr.Text, txtUpdStationFr.Text, out string frValue, out double frHours)) return;

                double totalHours = saHours + suHours + moHours + tuHours + weHours + thHours + frHours;

                if (totalHours == 0)
                {
                    MessageBox.Show("Please enter at least one working day for this schedule.", "No Shifts", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // --- 4. Overtime warning ---
                if (totalHours > 40)
                {
                    MessageBoxResult otConfirm = MessageBox.Show(
                        $"This schedule totals {totalHours:F1} hours, which exceeds 40 hours per week. Continue saving?",
                        "Overtime Warning", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (otConfirm != MessageBoxResult.Yes) return;
                }

                string shift = txtUpdShift.Text.Trim();
                if (shift.Length > 30)
                {
                    MessageBox.Show("Shift label cannot exceed 30 characters.", "Invalid Shift", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // --- 6. Confirm before writing ---
                double totalCost = Math.Round(totalHours * hourlyRate, 2);

                MessageBoxResult confirm = MessageBox.Show(
                    $"Update Schedule {schedId} for '{empName}'?\n\n" +
                    $"Total hours: {totalHours:F1}\n" +
                    $"Total cost: ${totalCost:F2}",
                    "Confirm Update", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (confirm != MessageBoxResult.Yes) return;

                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
            UPDATE Schedules SET
                Shift      = @shift,
                Monday     = @mon,
                Tuesday    = @tue,
                Wednesday  = @wed,
                Thursday   = @thu,
                Friday     = @fri,
                Saturday   = @sat,
                Sunday     = @sun,
                TotalHours = @totalHours,
                TotalCost  = @totalCost
            WHERE ScheduleID = @id";

                cmd.Parameters.AddWithValue("@shift", string.IsNullOrEmpty(shift) ? (object)DBNull.Value : shift);
                cmd.Parameters.AddWithValue("@mon", moValue);
                cmd.Parameters.AddWithValue("@tue", tuValue);
                cmd.Parameters.AddWithValue("@wed", weValue);
                cmd.Parameters.AddWithValue("@thu", thValue);
                cmd.Parameters.AddWithValue("@fri", frValue);
                cmd.Parameters.AddWithValue("@sat", saValue);
                cmd.Parameters.AddWithValue("@sun", suValue);
                cmd.Parameters.AddWithValue("@totalHours", totalHours);
                cmd.Parameters.AddWithValue("@totalCost", totalCost);
                cmd.Parameters.AddWithValue("@id", schedId);

                int rowsAffected = cmd.ExecuteNonQuery();

                if (rowsAffected == 0)
                {
                    MessageBox.Show($"No schedule found with ID {schedId}.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                MessageBox.Show(
          $"Schedule updated for '{empName}'.\n\nTotal hours: {totalHours:F1}\nTotal cost: ${totalCost:F2}",
          "Success", MessageBoxButton.OK, MessageBoxImage.Information);

                // Clear the update form
                txtUpdSchedID.Text = "";
                txtUpdShift.Text = "";
                txtUpdStartSa.Text = ""; txtUpdEndSa.Text = ""; txtUpdBreakSa.Text = ""; txtUpdStationSa.Text = "";
                txtUpdStartSu.Text = ""; txtUpdEndSu.Text = ""; txtUpdBreakSu.Text = ""; txtUpdStationSu.Text = "";
                txtUpdStartMo.Text = ""; txtUpdEndMo.Text = ""; txtUpdBreakMo.Text = ""; txtUpdStationMo.Text = "";
                txtUpdStartTu.Text = ""; txtUpdEndTu.Text = ""; txtUpdBreakTu.Text = ""; txtUpdStationTu.Text = "";
                txtUpdStartWe.Text = ""; txtUpdEndWe.Text = ""; txtUpdBreakWe.Text = ""; txtUpdStationWe.Text = "";
                txtUpdStartTh.Text = ""; txtUpdEndTh.Text = ""; txtUpdBreakTh.Text = ""; txtUpdStationTh.Text = "";
                txtUpdStartFr.Text = ""; txtUpdEndFr.Text = ""; txtUpdBreakFr.Text = ""; txtUpdStationFr.Text = "";

                LoadAllSchedules();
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
