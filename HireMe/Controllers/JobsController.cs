using System.Security.Claims;
using HireMe.Consts;
using HireMe.Contracts.Job.Requests;
using HireMe.Contracts.Job.Responses;
using HireMe.SeedingData;
using HireMe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HireMe.Controllers
{
    [Route("[controller]")] 
    [ApiController]
    public class JobsController : ControllerBase
    {
        private readonly IJobService _jobService;

        public JobsController(IJobService jobService)
        {
            _jobService = jobService;
        }

        /// <summary>
        /// Creates a new job posting
        /// </summary>
        /// <remarks>
        /// This endpoint allows authenticated employers to create a new job posting.
        /// The employer ID is extracted from the JWT token.
        /// 
        /// Sample request:
        /// 
        ///     POST /Jobs
        ///     {
        ///         "jobTitle": "Software Developer",
        ///         "salary": 5000.00,
        ///         "hasAccommodation": true,
        ///         "workDays": 31,
        ///         "governorateId": 1,
        ///         "gender": 0,
        ///         "shiftStartTime": "09:00:00",
        ///         "shiftEndTime": "17:00:00",
        ///         "address": "123 Main Street, Cairo",
        ///         "description": "We are looking for an experienced software developer",
        ///         "experience": "3+ years of experience required"
        ///     }
        ///     
        /// WorkDays is a bitmask (Saturday=1, Sunday=2, Monday=4, Tuesday=8, Wednesday=16, Thursday=32, Friday=64) that min value is 1 and max value is 127.
        /// Gender: 0 = Any, 1 = Male, 2 = Female
        /// to get GovernorateId refer to /Governorates endpoint.
        /// </remarks>
        /// <param name="request">The job creation request containing all job details</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="200">Job created successfully</response>
        /// <response code="400">
        /// Bad request - Possible errors:
        /// - InvalidGovernorate: The specified governorate does not exist
        /// - Validation errors: Missing or invalid required fields
        /// </response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        /// 
        [HttpPost]
        [Authorize (Roles = DefaultRoles.Employer)]
        [Produces("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> CreateJob([FromBody] JobRequest request, CancellationToken cancellationToken)
        {
            var employerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _jobService.CreateJobAsync(employerId!, request, cancellationToken);

            return result.IsSuccess ? Ok() : BadRequest(result.Error);
        }

        /// <summary>
        /// Retrieves detailed information about a specific job
        /// </summary>
        /// <remarks>
        /// This endpoint returns comprehensive details about a job posting identified by its ID.
        /// No authentication is required to access this endpoint.
        /// 
        /// Sample request:
        /// 
        ///     GET /Jobs/5
        ///     
        /// Sample response:
        /// 
        ///     {
        ///         "id": 5,
        ///         "jobTitle": "Software Developer",
        ///         "salary": 5000.00,
        ///         "hasAccommodation": true,
        ///         "workingDaysPerWeek": 5,
        ///         "workingHoursPerDay": 8,
        ///         "gender": 0,
        ///         "shiftType": 0,
        ///         "shiftStartTime": "09:00:00",
        ///         "shiftEndTime": "17:00:00",
        ///         "address": "123 Main Street, Cairo",
        ///         "description": "We are looking for an experienced software developer",
        ///         "experience": "3+ years of experience required",
        ///         "governorateName": "القاهرة",
        ///         "workingDaysInArabic": ["السبت", "الأحد", "الاثنين", "الثلاثاء", "الأربعاء"]
        ///     }
        ///     
        /// Response Fields:
        /// - id: Unique identifier of the job
        /// - jobTitle: Title/position of the job
        /// - salary: Monthly salary in the local currency
        /// - hasAccommodation: Whether accommodation is provided (true/false)
        /// - workingDaysPerWeek: Number of working days per week
        /// - workingHoursPerDay: Number of working hours per day
        /// - gender: Preferred gender for the position
        ///   * 0 = Any (no preference)
        ///   * 1 = Male
        ///   * 2 = Female
        /// - shiftType: Type of work shift
        ///   * 0 = Morning (starts before 12 PM)
        ///   * 1 = Night (starts at or after 12 PM)
        /// - shiftStartTime: Start time of the work shift (HH:mm:ss format)
        /// - shiftEndTime: End time of the work shift (HH:mm:ss format)
        /// - address: Physical location address of the job
        /// - description: Detailed description of the job responsibilities
        /// - experience: Required experience or qualifications
        /// - governorateName: Name of the governorate/region in Arabic
        /// - workingDaysInArabic: List of working days in Arabic (e.g., ["السبت", "الأحد", ...])
        /// </remarks>
        /// <param name="id">The unique identifier of the job</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="200">Returns the job details with all information including translated fields</response>
        /// <response code="400">Bad request - Possible errors:
        /// - JobNotFound: The specified job ID does not exist
        /// </response>
        [HttpGet("{id}")]
        [Authorize]
        [Produces("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetJobById([FromRoute] int id, CancellationToken cancellationToken)
        {
            var result = await _jobService.GetJobByIdAsync(id, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }



        /// <summary>
        /// Closes a job posting
        /// </summary>
        /// <remarks>
        /// This endpoint closes an active job posting, preventing further applications.
        /// The job status will be updated to closed.
        /// 
        /// Sample request:
        /// 
        ///     PUT /Jobs/5/close
        ///     
        /// </remarks>
        /// <param name="id">The unique identifier of the job to close</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="204">Job closed successfully</response>
        /// <response code="400">Bad request - Possible errors:
        /// - JobNotFound: The specified job ID does not exist
        /// - JobAlreadyClosed: The job is already closed
        /// </response>
        [HttpPut("{id}/close")]
        [Authorize (Roles = DefaultRoles.Employer)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> CloseJob([FromRoute] int id, CancellationToken cancellationToken)
        {
            var result = await _jobService.CloseJobAsync(id, cancellationToken);
            return result.IsSuccess ? NoContent() : BadRequest(result.Error);
        }

        /// <summary>
        /// Updates an existing job posting
        /// </summary>
        /// <remarks>
        /// This endpoint allows authenticated employers to update their job postings.
        /// Jobs can only be updated if there are no applications with "Applied" status.
        /// Jobs with only Rejected, Withdrawn, or other non-Applied applications can be updated.
        /// 
        /// Sample request:
        /// 
        ///     PUT /Jobs/5
        ///     {
        ///         "jobTitle": "Senior Software Developer",
        ///         "salary": 6000.00,
        ///         "hasAccommodation": true,
        ///         "workDays": 31,
        ///         "governorateId": 1,
        ///         "gender": 0,
        ///         "shiftStartTime": "09:00:00",
        ///         "shiftEndTime": "18:00:00",
        ///         "address": "456 New Street, Cairo",
        ///         "description": "Updated job description",
        ///         "experience": "5+ years of experience required"
        ///     }
        ///     
        /// WorkDays is a bitmask (Saturday=1, Sunday=2, Monday=4, Tuesday=8, Wednesday=16, Thursday=32, Friday=64) that min value is 1 and max value is 127.
        /// Gender: 0 = Any, 1 = Male, 2 = Female
        /// </remarks>
        /// <param name="id">The unique identifier of the job to update</param>
        /// <param name="request">The job update request containing all job details</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="204">Job updated successfully</response>
        /// <response code="400">
        /// Bad request - Possible errors:
        /// - JobNotFound: The specified job does not exist
        /// - JobNotOwnedByEmployer: You do not have permission to update this job
        /// - JobCannotBeUpdated: Cannot update job with pending applications (Applied status)
        /// - InvalidGovernorate: The specified governorate does not exist
        /// - Validation errors: Missing or invalid required fields
        /// </response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        /// <response code="403">Forbidden - User must be an employer</response>
        [HttpPut("{id}")]
        [Authorize(Roles = DefaultRoles.Employer)]
        [Produces("application/json")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> UpdateJob([FromRoute] int id, [FromBody] JobRequest request, CancellationToken cancellationToken)
        {
            var employerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _jobService.UpdateJobAsync(employerId!, id, request, cancellationToken);

            return result.IsSuccess ? NoContent() : BadRequest(result.Error);
        }

        /// <summary>
        /// Retrieves published jobs with advanced filtering, pagination, and sorting for worker job search
        /// </summary>
        /// <remarks>
        /// This endpoint provides comprehensive job search functionality with multiple filters, pagination, and sorting options.
        /// Workers can search for jobs using various criteria including location, salary, working hours, shift preferences, and employer ratings.
        /// All query parameters are optional except pagination defaults.
        /// 
        /// ---
        /// 
        /// ## Query Parameters
        /// 
        /// ### **Location Filters**
        /// - **GovernorateId** (integer, optional): Filter by specific governorate
        ///   - Valid range: 1-27 (Egyptian governorates)
        ///   - Example: `GovernorateId=1` (Cairo)
        /// 
        /// ### **Salary Filters**
        /// - **MinSalary** (decimal, optional): Minimum salary threshold
        ///   - Must be ≥ 0
        ///   - Max 2 decimal places (e.g., 3000.50)
        ///   - Example: `MinSalary=3000`
        /// 
        /// - **MaxSalary** (decimal, optional): Maximum salary threshold
        ///   - Must be ≥ 0 and ≥ MinSalary
        ///   - Max 2 decimal places
        ///   - Example: `MaxSalary=6000`
        /// 
        /// ### **Working Hours Filters**
        /// - **MinWorkingHoursPerDay** (integer, optional): Minimum daily working hours
        ///   - Valid range: 1-24
        ///   - Must be ≤ MaxWorkingHoursPerDay
        ///   - Example: `MinWorkingHoursPerDay=6`
        /// 
        /// - **MaxWorkingHoursPerDay** (integer, optional): Maximum daily working hours
        ///   - Valid range: 1-24
        ///   - Example: `MaxWorkingHoursPerDay=8`
        /// 
        /// ### **Working Days Filters**
        /// - **MinWorkingDaysPerWeek** (integer, optional): Minimum days per week
        ///   - Valid range: 1-7
        ///   - Must be ≤ MaxWorkingDaysPerWeek
        ///   - Example: `MinWorkingDaysPerWeek=5`
        /// 
        /// - **MaxWorkingDaysPerWeek** (integer, optional): Maximum days per week
        ///   - Valid range: 1-7
        ///   - Example: `MaxWorkingDaysPerWeek=6`
        /// 
        /// - **SpecificWorkDays** (integer, optional): Filter by specific days using bitmask
        ///   - Valid range: 1-127
        ///   - Bitmask values: Saturday=1, Sunday=2, Monday=4, Tuesday=8, Wednesday=16, Thursday=32, Friday=64
        ///   - Combine with addition: Sat+Mon+Wed = 1+4+16 = 21
        ///   - Example: `SpecificWorkDays=21`
        /// 
        /// ### **Gender Filter**
        /// - **Gender** (integer, optional): Preferred worker gender for the job
        ///   - **0** = Any (no preference)
        ///   - **1** = Male
        ///   - **2** = Female
        ///   - Example: `Gender=0`
        /// 
        /// ### **Shift Filters**
        /// - **ShiftType** (integer, optional): Type of work shift
        ///   - **0** = Morning shift
        ///   - **1** = Night shift
        ///   - Example: `ShiftType=0`
        /// 
        /// - **HasAccommodation** (boolean, optional): Filter by accommodation availability
        ///   - `true` = Only jobs with accommodation
        ///   - `false` = Only jobs without accommodation
        ///   - Example: `HasAccommodation=true`
        /// 
        /// ### **Quality Filters**
        /// - **MinEmployerRating** (decimal, optional): Minimum employer average rating
        ///   - Valid range: 0.0-5.0
        ///   - Max 1 decimal place (e.g., 4.5)
        ///   - Example: `MinEmployerRating=4.0`
        /// 
        /// - **PostedWithinDays** (integer, optional): Filter by job posting recency
        ///   - Valid range: 1-365 days
        ///   - Example: `PostedWithinDays=7` (last week)
        /// 
        /// ### **Search Filter**
        /// - **SearchKeyword** (string, optional): Text search in job title and description
        ///   - Min length: 2 characters
        ///   - Max length: 200 characters
        ///   - Cannot be empty/whitespace only
        ///   - Example: `SearchKeyword=driver`
        /// 
        /// ### **Pagination**
        /// - **PageNumber** (integer, default: 1): Page number to retrieve
        ///   - Must be ≥ 1
        ///   - Example: `PageNumber=2`
        /// 
        /// - **PageSize** (integer, default: 20): Number of results per page
        ///   - Valid range: 1-100
        ///   - Example: `PageSize=50`
        /// 
        /// ### **Sorting**
        /// - **SortBy** (integer, optional, default: 0): Sort field
        ///   - **0** = Date (newest first when descending)
        ///   - **1** = Salary
        ///   - **2** = Employer Rating
        ///   - Example: `SortBy=1`
        /// 
        /// - **SortOrder** (integer, default: 1): Sort direction
        ///   - **0** = Ascending (lowest to highest)
        ///   - **1** = Descending (highest to lowest)
        ///   - Example: `SortOrder=1`
        /// 
        /// ---
        /// 
        /// ## Request Examples
        /// 
        /// ### Example 1: Basic Keyword Search
        /// ```
        /// GET /Jobs?SearchKeyword=security&amp;PageSize=20
        /// ```
        /// 
        /// ### Example 2: Morning Shift Jobs with Salary Range in Cairo
        /// ```
        /// GET /Jobs?GovernorateId=1&amp;ShiftType=0&amp;MinSalary=3000&amp;MaxSalary=5000
        ///     &amp;MinWorkingHoursPerDay=6&amp;MaxWorkingHoursPerDay=8
        ///     &amp;HasAccommodation=true&amp;SortBy=1&amp;SortOrder=1
        /// ```
        /// 
        /// ### Example 3: Part-time Jobs for Recent Postings
        /// ```
        /// GET /Jobs?MinWorkingDaysPerWeek=2&amp;MaxWorkingDaysPerWeek=4
        ///     &amp;PostedWithinDays=7&amp;SortBy=0&amp;SortOrder=1
        /// ```
        /// 
        /// ### Example 4: Jobs on Specific Days (Weekend Work)
        /// ```
        /// GET /Jobs?SpecificWorkDays=3&amp;MinSalary=4000
        /// ```
        /// (Saturday=1 + Sunday=2 = 3)
        /// 
        /// ### Example 5: High-Rated Employers Only
        /// ```
        /// GET /Jobs?MinEmployerRating=4.5&amp;SortBy=2&amp;SortOrder=1
        /// ```
        /// 
        /// ---
        /// 
        /// ## Success Response (200 OK)
        /// 
        /// ```json
        /// {
        ///   "jobs": [
        ///     {
        ///       "id": 15,
        ///       "jobTitle": "Security Guard",
        ///       "salary": 4500.00,
        ///       "governorateName": "القاهرة",
        ///       "numberOfQuestions": 3,
        ///       "numberOfApplications": 8,
        ///       "workingHoursPerDay": 8,
        ///       "workingDaysPerWeek": 6,
        ///       "createdAt": "2026-02-10T14:30:00Z",
        ///       "isUpdated": false,
        ///       "employer": {
        ///         "id": "abc123-def456-ghi789",
        ///         "name": "Ahmed Hassan",
        ///         "imageUrl": "https://api.example.com/images/profiles/abc123.jpg",
        ///         "rate": 4.8,
        ///         "rateCount": 42
        ///       }
        ///     },
        ///     {
        ///       "id": 22,
        ///       "jobTitle": "Warehouse Security",
        ///       "salary": 3800.50,
        ///       "governorateName": "الجيزة",
        ///       "numberOfQuestions": 5,
        ///       "numberOfApplications": 15,
        ///       "workingHoursPerDay": 12,
        ///       "workingDaysPerWeek": 5,
        ///       "createdAt": "2026-02-08T09:15:00Z",
        ///       "isUpdated": true,
        ///       "employer": {
        ///         "id": "xyz789-uvw123-rst456",
        ///         "name": "Sara Mohamed",
        ///         "imageUrl": null,
        ///         "rate": 4.2,
        ///         "rateCount": 18
        ///       }
        ///     }
        ///   ],
        ///   "totalCount": 145,
        ///   "pageNumber": 1,
        ///   "pageSize": 20,
        ///   "totalPages": 8,
        ///   "hasPreviousPage": false,
        ///   "hasNextPage": true
        /// }
        /// ```
        /// 
        /// ---
        /// 
        /// ## Error Response (400 Bad Request)
        /// 
        /// ### Validation Error Example:
        /// ```json
        /// {
        ///   "type": "https://tools.ietf.org/html/rfc7231#section-6.5.1",
        ///   "title": "One or more validation errors occurred.",
        ///   "status": 400,
        ///   "errors": {
        ///     "MinSalary": [
        ///       "Minimum salary must have at most 2 decimal places."
        ///     ],
        ///     "SalaryRange": [
        ///       "Minimum salary cannot be greater than maximum salary."
        ///     ],
        ///     "PageSize": [
        ///       "Page size must be between 1 and 100."
        ///     ]
        ///   }
        /// }
        /// ```
        /// 
        /// ### Common Validation Errors:
        /// - **Salary errors**: Negative values, too many decimals, min &gt; max
        /// - **Range errors**: Min greater than max for hours/days
        /// - **Pagination errors**: PageNumber &lt; 1, PageSize &gt; 100
        /// - **Search errors**: Keyword too short (&lt;2 chars) or too long (&gt;200 chars)
        /// - **Enum errors**: Invalid values for Gender, ShiftType, SortBy, SortOrder
        /// - **Governorate errors**: ID not in range 1-27
        /// - **Rating errors**: Value not in 0-5 range or more than 1 decimal place
        /// - **Days errors**: PostedWithinDays not in 1-365 range
        /// - **Bitmask errors**: SpecificWorkDays not in 1-127 range
        /// 
        /// </remarks>
        /// <param name="filter">Job filter, pagination, and sorting parameters (all optional except defaults)</param>
        /// <param name="cancellationToken">Cancellation token for request cancellation</param>
        /// <response code="200">Successfully retrieved filtered and paginated jobs with metadata</response>
        /// <response code="400">Bad request - One or more validation errors in filter parameters</response>
        [HttpGet]
        [AllowAnonymous]
        [Produces("application/json")]
        [ProducesResponseType(typeof(PagedJobsResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetAllJobs([FromQuery] JobFilterRequest filter, CancellationToken cancellationToken)
        {
            var result = await _jobService.GetAllJobsAsync(filter, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }

        
    }
}
