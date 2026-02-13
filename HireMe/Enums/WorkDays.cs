namespace HireMe.Enums
{
    /// <summary>
    /// Days of the week represented as flags for bitmask operations.
    /// Combine values using bitwise OR (|) or addition (+) to select multiple days.
    /// Example: Saturday (1) + Monday (4) + Wednesday (16) = 21
    /// This represents a job that requires work on Saturday, Monday, and Wednesday.
    /// </summary>
    [Flags]
    public enum WorkDays
    {
        None      = 0,   // No days selected
        Saturday  = 1,   // 2^0
        Sunday    = 2,   // 2^1
        Monday    = 4,   // 2^2
        Tuesday   = 8,   // 2^3
        Wednesday = 16,  // 2^4
        Thursday  = 32,  // 2^5
        Friday    = 64   // 2^6
    }
}