namespace StafflyApp.Data;

internal static class DemoAccounts
{
    // Stable BCrypt hashes keep EF seed snapshots deterministic. Demo credentials are documented in README.
    internal const string AdminHash = "$2a$11$F3ZNj80ggRj/eAdMrvdUFuXGuuYFm16./i8XGrCRXNBnAxgRj2Ape";
    internal const string ManagerHash = "$2a$11$wnfji/ATbKa4imu1i5HnqOqKqwM3X9Jsck3DURiizRNPQoV3yoIDq";
    internal const string StaffHash = "$2a$11$50OcfOBk1omGAbViEeL68OwoQFd7j/kWqrXwfNS83bEN9sayijum6";
}
