using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace DineOps
{
    /// <summary>
    /// Handles database setup and connection creation.
    /// Database lives at: %LOCALAPPDATA%\DineOps\DineOps.db
    /// </summary>
    public static class DatabaseHelper
    {
        // Folder: C:\Users\<user>\AppData\Local\DineOps
        public static readonly string AppFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DineOps");

        // File: C:\Users\<user>\AppData\Local\DineOps\DineOps.db
        public static readonly string DbPath = Path.Combine(AppFolder, "DineOps.db");

        // "Foreign Keys=True" enables FK enforcement on every connection opened with this string
        public static readonly string ConnectionString = $"Data Source={DbPath};Foreign Keys=True";

        /// <summary>
        /// Creates the app folder and database (with all tables) if they don't already exist.
        /// Safe to call every startup — uses CREATE TABLE IF NOT EXISTS.
        /// </summary>
        public static void InitializeDatabase()
        {
            // 1. Create the folder in LocalAppData if missing
            if (!Directory.Exists(AppFolder))
            {
                Directory.CreateDirectory(AppFolder);
            }

            // 2. Open connection (SQLite creates the .db file automatically on first open)
            using var connection = new SqliteConnection(ConnectionString);
            connection.Open();

            // 3. Create all tables if they don't exist
            using var command = connection.CreateCommand();
            command.CommandText = @"
                CREATE TABLE IF NOT EXISTS Employees (
                    EmployeeID    TEXT PRIMARY KEY NOT NULL,
                    Name          TEXT NOT NULL,
                    Role          TEXT,
                    Phone         TEXT,
                    Email         TEXT,
                    HireDate      TEXT,
                    Status        TEXT,
                    HourlyRate    REAL,
                    OvertimeRate  REAL
                );

                CREATE TABLE IF NOT EXISTS Schedules (
                    ScheduleID        INTEGER PRIMARY KEY AUTOINCREMENT,
                    EmployeeID        TEXT NOT NULL,
                    Name              TEXT,
                    Shift             TEXT,
                    Monday            TEXT,
                    Tuesday           TEXT,
                    Wednesday         TEXT,
                    Thursday          TEXT,
                    Friday            TEXT,
                    Saturday          TEXT,
                    Sunday            TEXT,
                    TotalHours  REAL,
                    TotalCost   REAL
                );

                CREATE TABLE IF NOT EXISTS Clocks (
                    ClockID            INTEGER PRIMARY KEY AUTOINCREMENT,
                    EmployeeID         TEXT NOT NULL,
                    Name               TEXT,
                    ClockedIn          TEXT,
                    ClockedOut         TEXT,
                    TotalHoursWorked   REAL,
                    TotalCost          REAL,
                    VarianceHours      REAL,
                    VarianceCost       REAL,
                    Date               TEXT
                );

                CREATE TABLE IF NOT EXISTS TipsPay (
                    TipsID       INTEGER PRIMARY KEY AUTOINCREMENT,
                    EmployeeID   TEXT NOT NULL,
                    Name         TEXT,
                    Tips         REAL,
                    Date         TEXT
                );
            ";
            command.ExecuteNonQuery();
        }

        /// <summary>
        /// Creates and opens a new SqliteConnection. Caller is responsible for disposing.
        /// Use inside a 'using' block in your button handlers.
        /// </summary>
        public static SqliteConnection CreateConnection()
        {
            var connection = new SqliteConnection(ConnectionString);
            connection.Open();
            return connection;
        }
    }
}
