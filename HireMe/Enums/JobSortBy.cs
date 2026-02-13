namespace HireMe.Enums
{
    /// <summary>
    /// Specifies the field by which job results should be sorted
    /// </summary>
    public enum JobSortBy
    {
        /// <summary>
        /// Sort by job posting date (default)
        /// </summary>
        Date = 0,

        /// <summary>
        /// Sort by salary amount
        /// </summary>
        Salary = 1,

        /// <summary>
        /// Sort by employer average rating
        /// </summary>
        Rating = 2
    }
}
