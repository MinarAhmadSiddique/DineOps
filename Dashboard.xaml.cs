using Microsoft.Data.Sqlite;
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

namespace DineOps
{
    /// <summary>
    /// Interaction logic for Dashboard.xaml
    /// </summary>
    public partial class Dashboard : UserControl
    {
        public Dashboard()
        {
            InitializeComponent();
            this.IsVisibleChanged += Dashboard_IsVisibleChanged;
        }

        private void Dashboard_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (this.IsVisible)
            {
                LoadDashboard();
            }
        }

        private void LoadDashboard()
        {
            try
            {
                using var conn = new SqliteConnection(DatabaseHelper.ConnectionString);
                conn.Open();

                LoadTodaySection(conn);
                LoadWeekSection(conn);
                LoadMonthSection(conn);
                LoadFortnightSection(conn);
                LoadReportSection(conn);
                LoadRecommendationsSection(conn);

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

        // ============================================================
        // TODAY SECTION
        // ============================================================
        private void LoadTodaySection(SqliteConnection conn)
        {
            string today = DateTime.Today.ToString("yyyy-MM-dd");
            string todayDayName = DateTime.Today.DayOfWeek.ToString();  // "Sunday" etc.

            // ---- 1. Expected today: count of employees scheduled today (day column non-blank, non-OFF) ----
            int expectedCount = 0;
            var expectedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using (var cmd = conn.CreateCommand())
            {
                // Day column is a controlled enum (DayOfWeek), safe to interpolate
                cmd.CommandText = $@"
                    SELECT EmployeeID
                    FROM Schedules
                    WHERE {todayDayName} IS NOT NULL
                      AND TRIM({todayDayName}) <> ''
                      AND UPPER(TRIM({todayDayName})) <> 'OFF'";

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    if (!reader.IsDBNull(0))
                        expectedIds.Add(reader.GetString(0));
                }
            }
            expectedCount = expectedIds.Count;

            // ---- 2. Clocked in today: distinct employees with any clock record today ----
            var clockedInIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT DISTINCT EmployeeID FROM Clocks WHERE Date = @date";
                cmd.Parameters.AddWithValue("@date", today);

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    if (!reader.IsDBNull(0))
                        clockedInIds.Add(reader.GetString(0));
                }
            }
            int clockedInCount = clockedInIds.Count;

            // ---- 3. No-shows: scheduled today but never clocked in ----
            int noShowCount = 0;
            foreach (string id in expectedIds)
            {
                if (!clockedInIds.Contains(id)) noShowCount++;
            }

            // ---- 4. Hours clocked in + Labor cost + Variance hours/cost (sum from Clocks today) ----
            double hoursToday = 0;
            double laborCostToday = 0;
            double varianceHrsToday = 0;
            double varianceCostToday = 0;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
                    SELECT COALESCE(SUM(TotalHoursWorked), 0),
                           COALESCE(SUM(TotalCost), 0),
                           COALESCE(SUM(VarianceHours), 0),
                           COALESCE(SUM(VarianceCost), 0)
                    FROM Clocks
                    WHERE Date = @date";
                cmd.Parameters.AddWithValue("@date", today);

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    hoursToday = reader.IsDBNull(0) ? 0 : reader.GetDouble(0);
                    laborCostToday = reader.IsDBNull(1) ? 0 : reader.GetDouble(1);
                    varianceHrsToday = reader.IsDBNull(2) ? 0 : reader.GetDouble(2);
                    varianceCostToday = reader.IsDBNull(3) ? 0 : reader.GetDouble(3);
                }
            }

            // ---- 5. Tips collected today ----
            double tipsToday = 0;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COALESCE(SUM(Tips), 0) FROM TipsPay WHERE Date = @date";
                cmd.Parameters.AddWithValue("@date", today);

                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                    tipsToday = Convert.ToDouble(result);
            }

            // ---- Push to UI ----
            txtTodayExpected.Text = expectedCount.ToString();
            txtTodayClockedIn.Text = clockedInCount.ToString();
            txtTodayNoShows.Text = noShowCount.ToString();
            txtTodayHoursClockedIn.Text = $"{hoursToday:F1}";
            txtTodayVarianceHours.Text = $"{varianceHrsToday:+0.0;-0.0;0.0}";
            txtTodayLaborCost.Text = $"${laborCostToday:F2}";
            txtTodayVarianceCost.Text = $"{varianceCostToday:+$0.00;-$0.00;$0.00}";
            txtTodayTips.Text = $"${tipsToday:F2}";

            // Color-code variance: red if over budget/hours, green if under, neutral if zero
            txtTodayVarianceHours.Foreground = VarianceBrush(varianceHrsToday);
            txtTodayVarianceCost.Foreground = VarianceBrush(varianceCostToday);
        }

        // ============================================================
        // LAST 7 DAYS SECTION
        // ============================================================
        private void LoadWeekSection(SqliteConnection conn)
        {
            string weekStart = DateTime.Today.AddDays(-6).ToString("yyyy-MM-dd");  // 7 days inclusive of today
            string weekEnd = DateTime.Today.ToString("yyyy-MM-dd");

            double weekHours = 0;
            double weekLaborCost = 0;
            double weekVarianceHrs = 0;
            double weekVarianceCost = 0;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
                    SELECT COALESCE(SUM(TotalHoursWorked), 0),
                           COALESCE(SUM(TotalCost), 0),
                           COALESCE(SUM(VarianceHours), 0),
                           COALESCE(SUM(VarianceCost), 0)
                    FROM Clocks
                    WHERE Date BETWEEN @start AND @end";
                cmd.Parameters.AddWithValue("@start", weekStart);
                cmd.Parameters.AddWithValue("@end", weekEnd);

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    weekHours = reader.IsDBNull(0) ? 0 : reader.GetDouble(0);
                    weekLaborCost = reader.IsDBNull(1) ? 0 : reader.GetDouble(1);
                    weekVarianceHrs = reader.IsDBNull(2) ? 0 : reader.GetDouble(2);
                    weekVarianceCost = reader.IsDBNull(3) ? 0 : reader.GetDouble(3);
                }
            }

            double weekTips = 0;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COALESCE(SUM(Tips), 0) FROM TipsPay WHERE Date BETWEEN @start AND @end";
                cmd.Parameters.AddWithValue("@start", weekStart);
                cmd.Parameters.AddWithValue("@end", weekEnd);

                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                    weekTips = Convert.ToDouble(result);
            }

            txtWeekHours.Text = $"{weekHours:F1}";
            txtWeekLaborCost.Text = $"${weekLaborCost:F2}";
            txtWeekVarianceHours.Text = $"{weekVarianceHrs:+0.0;-0.0;0.0}";
            txtWeekVarianceCost.Text = $"{weekVarianceCost:+$0.00;-$0.00;$0.00}";
            txtWeekTips.Text = $"${weekTips:F2}";

            txtWeekVarianceHours.Foreground = VarianceBrush(weekVarianceHrs);
            txtWeekVarianceCost.Foreground = VarianceBrush(weekVarianceCost);
        }

        // ============================================================
        // Variance brush:
        //   positive = over schedule (red — costs more than planned)
        //   negative = under schedule (green — under budget, but could mean understaffed)
        //   zero     = neutral
        // ============================================================
        private System.Windows.Media.Brush VarianceBrush(double value)
        {
            if (value > 0.01) return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xDC, 0x26, 0x26)); // red
            if (value < -0.01) return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x16, 0xA3, 0x4A)); // green
            return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0F, 0x17, 0x2A)); // neutral
        }

        private void LoadMonthSection(SqliteConnection conn)
        {
            string monthStart = DateTime.Today.AddDays(-29).ToString("yyyy-MM-dd");  // 30 days inclusive of today
            string monthEnd = DateTime.Today.ToString("yyyy-MM-dd");

            double monthHours = 0;
            double monthLaborCost = 0;
            double monthVarianceHrs = 0;
            double monthVarianceCost = 0;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
            SELECT COALESCE(SUM(TotalHoursWorked), 0),
                   COALESCE(SUM(TotalCost), 0),
                   COALESCE(SUM(VarianceHours), 0),
                   COALESCE(SUM(VarianceCost), 0)
            FROM Clocks
            WHERE Date BETWEEN @start AND @end";
                cmd.Parameters.AddWithValue("@start", monthStart);
                cmd.Parameters.AddWithValue("@end", monthEnd);

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    monthHours = reader.IsDBNull(0) ? 0 : reader.GetDouble(0);
                    monthLaborCost = reader.IsDBNull(1) ? 0 : reader.GetDouble(1);
                    monthVarianceHrs = reader.IsDBNull(2) ? 0 : reader.GetDouble(2);
                    monthVarianceCost = reader.IsDBNull(3) ? 0 : reader.GetDouble(3);
                }
            }

            double monthTips = 0;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COALESCE(SUM(Tips), 0) FROM TipsPay WHERE Date BETWEEN @start AND @end";
                cmd.Parameters.AddWithValue("@start", monthStart);
                cmd.Parameters.AddWithValue("@end", monthEnd);

                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                    monthTips = Convert.ToDouble(result);
            }

            txtMonthHours.Text = $"{monthHours:F1}";
            txtMonthLaborCost.Text = $"${monthLaborCost:F2}";
            txtMonthVarianceHours.Text = $"{monthVarianceHrs:+0.0;-0.0;0.0}";
            txtMonthVarianceCost.Text = $"{monthVarianceCost:+$0.00;-$0.00;$0.00}";
            txtMonthTips.Text = $"${monthTips:F2}";

            txtMonthVarianceHours.Foreground = VarianceBrush(monthVarianceHrs);
            txtMonthVarianceCost.Foreground = VarianceBrush(monthVarianceCost);
        }

        private void LoadFortnightSection(SqliteConnection conn)
        {
            string fortStart = DateTime.Today.AddDays(-13).ToString("yyyy-MM-dd");  // 14 days inclusive of today
            string fortEnd = DateTime.Today.ToString("yyyy-MM-dd");

            double fortHours = 0;
            double fortLaborCost = 0;
            double fortVarianceHrs = 0;
            double fortVarianceCost = 0;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
            SELECT COALESCE(SUM(TotalHoursWorked), 0),
                   COALESCE(SUM(TotalCost), 0),
                   COALESCE(SUM(VarianceHours), 0),
                   COALESCE(SUM(VarianceCost), 0)
            FROM Clocks
            WHERE Date BETWEEN @start AND @end";
                cmd.Parameters.AddWithValue("@start", fortStart);
                cmd.Parameters.AddWithValue("@end", fortEnd);

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    fortHours = reader.IsDBNull(0) ? 0 : reader.GetDouble(0);
                    fortLaborCost = reader.IsDBNull(1) ? 0 : reader.GetDouble(1);
                    fortVarianceHrs = reader.IsDBNull(2) ? 0 : reader.GetDouble(2);
                    fortVarianceCost = reader.IsDBNull(3) ? 0 : reader.GetDouble(3);
                }
            }

            double fortTips = 0;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COALESCE(SUM(Tips), 0) FROM TipsPay WHERE Date BETWEEN @start AND @end";
                cmd.Parameters.AddWithValue("@start", fortStart);
                cmd.Parameters.AddWithValue("@end", fortEnd);

                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                    fortTips = Convert.ToDouble(result);
            }

            txtFortHours.Text = $"{fortHours:F1}";
            txtFortLaborCost.Text = $"${fortLaborCost:F2}";
            txtFortVarianceHours.Text = $"{fortVarianceHrs:+0.0;-0.0;0.0}";
            txtFortVarianceCost.Text = $"{fortVarianceCost:+$0.00;-$0.00;$0.00}";
            txtFortTips.Text = $"${fortTips:F2}";

            txtFortVarianceHours.Foreground = VarianceBrush(fortVarianceHrs);
            txtFortVarianceCost.Foreground = VarianceBrush(fortVarianceCost);
        }




        private void LoadReportSection(SqliteConnection conn)
        {
            pnlReport.Children.Clear();

            string today = DateTime.Today.ToString("yyyy-MM-dd");
            string weekStart = DateTime.Today.AddDays(-6).ToString("yyyy-MM-dd");
            string fortStart = DateTime.Today.AddDays(-13).ToString("yyyy-MM-dd");
            string monthStart = DateTime.Today.AddDays(-29).ToString("yyyy-MM-dd");

            pnlReport.Children.Add(BuildReportParagraph("Today",
                BuildRangeNarrative(conn, today, today, "today")));

            pnlReport.Children.Add(BuildReportParagraph("Last 7 Days",
                BuildRangeNarrative(conn, weekStart, today, "the past week")));

            pnlReport.Children.Add(BuildReportParagraph("Last 14 Days",
                BuildRangeNarrative(conn, fortStart, today, "the past two weeks")));

            pnlReport.Children.Add(BuildReportParagraph("Last 30 Days",
                BuildRangeNarrative(conn, monthStart, today, "the past month")));
        }

        private string BuildRangeNarrative(SqliteConnection conn, string startIso, string endIso, string rangeLabel)
        {
            double hours = 0, laborCost = 0, varHours = 0, varCost = 0, tips = 0;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
            SELECT COALESCE(SUM(TotalHoursWorked), 0),
                   COALESCE(SUM(TotalCost), 0),
                   COALESCE(SUM(VarianceHours), 0),
                   COALESCE(SUM(VarianceCost), 0)
            FROM Clocks
            WHERE Date BETWEEN @start AND @end";
                cmd.Parameters.AddWithValue("@start", startIso);
                cmd.Parameters.AddWithValue("@end", endIso);

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    hours = reader.IsDBNull(0) ? 0 : reader.GetDouble(0);
                    laborCost = reader.IsDBNull(1) ? 0 : reader.GetDouble(1);
                    varHours = reader.IsDBNull(2) ? 0 : reader.GetDouble(2);
                    varCost = reader.IsDBNull(3) ? 0 : reader.GetDouble(3);
                }
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COALESCE(SUM(Tips), 0) FROM TipsPay WHERE Date BETWEEN @start AND @end";
                cmd.Parameters.AddWithValue("@start", startIso);
                cmd.Parameters.AddWithValue("@end", endIso);

                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                    tips = Convert.ToDouble(result);
            }

            if (hours == 0 && tips == 0)
                return $"No clock or tip activity recorded for {rangeLabel}.";

            var sb = new System.Text.StringBuilder();
            sb.Append($"Over {rangeLabel}, employees worked {hours:F1} hours costing ${laborCost:F2} in labor. ");

            if (tips > 0)
            {
                double tipsPerHour = hours > 0 ? tips / hours : 0;
                sb.Append($"Tips collected totaled ${tips:F2} (${tipsPerHour:F2} per labor hour). ");
            }

            if (Math.Abs(varHours) >= 1)
            {
                if (varHours > 0)
                    sb.Append($"Workers logged {varHours:F1} hours more than scheduled (${varCost:F2} above planned cost). ");
                else
                    sb.Append($"Workers logged {Math.Abs(varHours):F1} hours less than scheduled (${Math.Abs(varCost):F2} under planned cost). ");
            }
            else
            {
                sb.Append("Actual hours closely matched the schedule. ");
            }

            return sb.ToString().Trim();
        }

        private StackPanel BuildReportParagraph(string heading, string body)
        {
            var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };

            panel.Children.Add(new TextBlock
            {
                Text = heading,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0F, 0x17, 0x2A)),
                Margin = new Thickness(0, 0, 0, 4)
            });

            panel.Children.Add(new TextBlock
            {
                Text = body,
                FontSize = 13,
                Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x47, 0x55, 0x69)),
                TextWrapping = TextWrapping.Wrap
            });

            return panel;
        }

        private void LoadRecommendationsSection(SqliteConnection conn)
        {
            pnlRecommendations.Children.Clear();

            string monthStart = DateTime.Today.AddDays(-29).ToString("yyyy-MM-dd");
            string monthEnd = DateTime.Today.ToString("yyyy-MM-dd");

            double hours = 0, varHours = 0, varCost = 0, tips = 0;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
            SELECT COALESCE(SUM(TotalHoursWorked), 0),
                   COALESCE(SUM(VarianceHours), 0),
                   COALESCE(SUM(VarianceCost), 0)
            FROM Clocks
            WHERE Date BETWEEN @start AND @end";
                cmd.Parameters.AddWithValue("@start", monthStart);
                cmd.Parameters.AddWithValue("@end", monthEnd);

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    hours = reader.IsDBNull(0) ? 0 : reader.GetDouble(0);
                    varHours = reader.IsDBNull(1) ? 0 : reader.GetDouble(1);
                    varCost = reader.IsDBNull(2) ? 0 : reader.GetDouble(2);
                }
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COALESCE(SUM(Tips), 0) FROM TipsPay WHERE Date BETWEEN @start AND @end";
                cmd.Parameters.AddWithValue("@start", monthStart);
                cmd.Parameters.AddWithValue("@end", monthEnd);

                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                    tips = Convert.ToDouble(result);
            }

            var recommendations = new List<(string severity, string text)>();

            // No data
            if (hours == 0)
            {
                pnlRecommendations.Children.Add(BuildRecommendation("info",
                    "Not enough data in the last 30 days to generate recommendations. Continue logging clock-ins and tips."));
                return;
            }

            // Variance hours ratio
            double varianceRatio = hours > 0 ? Math.Abs(varHours) / hours : 0;

            if (varHours > 0 && varianceRatio > 0.10)
            {
                recommendations.Add(("red",
                    $"Labor hours ran {varHours:F1} hours over schedule this month ({varianceRatio:P0} of total). " +
                    "Review whether shifts are running long or whether scheduled hours need to be raised to match reality."));
            }
            else if (varHours < 0 && varianceRatio > 0.10)
            {
                recommendations.Add(("yellow",
                    $"Workers logged {Math.Abs(varHours):F1} hours less than scheduled. " +
                    "This saves money but may signal understaffing — check whether customer service is suffering."));
            }

            // Variance cost
            if (varCost > 500)
            {
                recommendations.Add(("red",
                    $"Labor cost ran ${varCost:F2} above plan over the past 30 days. " +
                    "Consider auditing schedules or shift lengths."));
            }

            // Tips per hour
            double tipsPerHour = hours > 0 ? tips / hours : 0;

            if (tipsPerHour > 0 && tipsPerHour < 3)
            {
                recommendations.Add(("yellow",
                    $"Tips per labor hour averaged ${tipsPerHour:F2} this month, which is on the low side for tipped staff. " +
                    "Consider reviewing service quality or table-coverage allocation."));
            }
            else if (tipsPerHour >= 8)
            {
                recommendations.Add(("green",
                    $"Strong tips at ${tipsPerHour:F2} per labor hour. Front-of-house team is performing well — " +
                    "consider acknowledging top earners."));
            }

            // No tips recorded despite hours worked
            if (hours > 80 && tips == 0)
            {
                recommendations.Add(("yellow",
                    "No tips recorded over 30 days despite significant hours worked. " +
                    "If your business takes tips, make sure they're being entered in the Tips & Pay module."));
            }

            // Empty state
            if (recommendations.Count == 0)
            {
                recommendations.Add(("green",
                    "No issues detected in the past 30 days. Labor hours, costs, and tips all look healthy."));
            }

            foreach (var (severity, text) in recommendations)
            {
                pnlRecommendations.Children.Add(BuildRecommendation(severity, text));
            }
        }

        private Border BuildRecommendation(string severity, string text)
        {
            System.Windows.Media.Color barColor;
            System.Windows.Media.Color bgColor;

            switch (severity)
            {
                case "red":
                    barColor = System.Windows.Media.Color.FromRgb(0xDC, 0x26, 0x26);
                    bgColor = System.Windows.Media.Color.FromRgb(0xFE, 0xF2, 0xF2);
                    break;
                case "yellow":
                    barColor = System.Windows.Media.Color.FromRgb(0xF5, 0x9E, 0x0B);
                    bgColor = System.Windows.Media.Color.FromRgb(0xFF, 0xFB, 0xEB);
                    break;
                case "green":
                    barColor = System.Windows.Media.Color.FromRgb(0x16, 0xA3, 0x4A);
                    bgColor = System.Windows.Media.Color.FromRgb(0xF0, 0xFD, 0xF4);
                    break;
                default:
                    barColor = System.Windows.Media.Color.FromRgb(0x64, 0x74, 0x8B);
                    bgColor = System.Windows.Media.Color.FromRgb(0xF8, 0xFA, 0xFC);
                    break;
            }

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var bar = new Border
            {
                Background = new System.Windows.Media.SolidColorBrush(barColor),
                CornerRadius = new CornerRadius(2)
            };
            Grid.SetColumn(bar, 0);
            grid.Children.Add(bar);

            var textBlock = new TextBlock
            {
                Text = text,
                FontSize = 13,
                Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0F, 0x17, 0x2A)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(12, 0, 0, 0)
            };
            Grid.SetColumn(textBlock, 1);
            grid.Children.Add(textBlock);

            return new Border
            {
                Background = new System.Windows.Media.SolidColorBrush(bgColor),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 8),
                Child = grid
            };
        }
    }
}
