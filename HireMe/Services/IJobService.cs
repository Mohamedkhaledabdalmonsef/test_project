using System.Numerics;
using Hangfire;
using HireMe.BackgroundJobs;
using HireMe.Consts;
using HireMe.Contracts.Job.Requests;
using HireMe.Contracts.Job.Responses;
using HireMe.CustomErrors;
using HireMe.CustomResult;
using HireMe.Enums;
using HireMe.Models;
using HireMe.Persistence;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace HireMe.Services
{
    public interface IJobService
    {
        Task<Result<Job>> CreateJobAsync(string employerId, JobRequest jobRequest, CancellationToken cancellationToken = default);
        Task<Result<JobResponse>> GetJobByIdAsync(int jobId, CancellationToken cancellationToken = default);
        Task<Result> CloseJobAsync(int jobId, CancellationToken cancellationToken = default);
        Task<Result<int>> GetLastJobIdForEmployerAsync(string employerId, CancellationToken cancellationToken = default);
        Task<Result<PagedJobsResponse>> GetAllJobsAsync(JobFilterRequest filter, CancellationToken cancellationToken = default);
        Task<Result> UpdateJobAsync(string employerId, int jobId, JobRequest request, CancellationToken cancellationToken = default);
    }

    public class JobService : IJobService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<JobService> _logger;
        public JobService(AppDbContext context, ILogger<JobService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<Result<Job>> CreateJobAsync(string employerId, JobRequest jobRequest, CancellationToken cancellationToken = default)
        {

            _logger.LogInformation("starting job creation process");

            bool IsValidGovernorate = await  _context.Governorates.AnyAsync(g => g.Id == jobRequest.GovernorateId, cancellationToken);
            if (!IsValidGovernorate)
            {
                _logger.LogWarning("job creation failed: Invalid governorate ID: {GovernorateId}", jobRequest.GovernorateId);
                return Result.Failure<Job>(JobErrors.InvalidGovernorate);
            }

            var job = jobRequest.Adapt<Job>();

            job.EmployerId = employerId;
            job.WorkingDaysPerWeek = CalculateWorkingDayPerWeek(jobRequest.WorkDays);
            job.WorkingHoursPerDay = CalculateShiftDurationHours(jobRequest.ShiftStartTime, jobRequest.ShiftEndTime);
            job.ShiftType =   jobRequest.ShiftStartTime.Hour < 12 ? ShiftType.Morning : ShiftType.Night;



            await _context.Jobs.AddAsync(job, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("job created successfully with ID: {JobId}", job.Id);
            return Result.Success(job);
        }

        private int CalculateWorkingDayPerWeek(int WorkDays)
        {
            return BitOperations.PopCount((uint)WorkDays);
        }

        private int CalculateShiftDurationHours(TimeOnly shiftStartTime, TimeOnly shiftEndTime)
        {
            DateTime start = new DateTime(1, 1, 1, shiftStartTime.Hour, shiftStartTime.Minute, shiftStartTime.Second);
            DateTime end = new DateTime(1, 1, 1, shiftEndTime.Hour, shiftEndTime.Minute, shiftEndTime.Second);

            if (end <= start)
            {
                end = end.AddDays(1);
            }

            var hours = (end - start).TotalHours;

            return (int)hours;
        }

        public async Task<Result<JobResponse>> GetJobByIdAsync(int jobId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Retrieving job with ID: {JobId}", jobId);

            var job = await _context.Jobs
                .Where(j => j.Id == jobId)
                .Select(j => new JobResponse
                {
                    Id = j.Id,
                    JobTitle = j.JobTitle,
                    Salary = j.Salary,
                    HasAccommodation = j.HasAccommodation,
                    WorkingDaysPerWeek = j.WorkingDaysPerWeek,
                    WorkingHoursPerDay = j.WorkingHoursPerDay,
                    Gender = j.Gender,
                    ShiftType = j.ShiftType,
                    ShiftStartTime = j.ShiftStartTime,
                    ShiftEndTime = j.ShiftEndTime,
                    Address = j.Address,
                    Description = j.Description,
                    Experience = j.Experience,
                    GovernorateName = j.Governorate!.NameArabic,
                    WorkingDaysInArabic = WorkDaysInArabic.GetDays(j.WorkDays),
                    Employer = new EmployerInfoResponse
                    {
                        Id = j.Employer!.Id,
                        Name = j.Employer.FirstName + " " + j.Employer.LastName,
                        ImageUrl = string.IsNullOrEmpty(j.Employer.ImageProfile) ? null : ImageProfileSettings.GetImageProfileUrl(j.Employer.ImageProfile),
                        Rate = j.Employer.AverageRating,
                        RateCount = j.Employer.TotalRatingsCount
                    }
                })
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);

            if (job is null)
            {
                _logger.LogWarning("Failed to retrieve job: Job with ID {JobId} not found", jobId);
                return Result.Failure<JobResponse>(JobErrors.JobNotFound);
            }

            _logger.LogInformation("Successfully retrieved job with ID: {JobId}", jobId);
            return Result.Success(job);
        }

        public async Task<Result> CloseJobAsync(int jobId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Attempting to close job with ID: {JobId}", jobId);

            var job = await _context.Jobs
                .FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);

            if (job is null)
            {
                _logger.LogWarning("Failed to close job: Job with ID {JobId} not found", jobId);
                return Result.Failure(JobErrors.JobNotFound);
            }

            if (job.Status == JobStatus.Closed)
            {
                _logger.LogWarning("Failed to close job: Job with ID {JobId} is already closed", jobId);
                return Result.Failure(JobErrors.JobAlreadyClosed);
            }

            job.Status = JobStatus.Closed;
            await _context.SaveChangesAsync(cancellationToken);

            // Enqueue background job to update all pending applications to JobClosed status
            BackgroundJob.Enqueue<IApplicationStatusBackgroundJob>(x => x.HandleJobClosureAsync(jobId));

            _logger.LogInformation("Successfully closed job with ID: {JobId} and enqueued background job to update applications", jobId);
            return Result.Success();
        }

        public async Task<Result<PagedJobsResponse>> GetAllJobsAsync(JobFilterRequest filter, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Retrieving jobs with filters - Page: {PageNumber}, PageSize: {PageSize}", filter.PageNumber, filter.PageSize);

            var query = _context.Jobs
                .Where(j => j.Status == JobStatus.Published)
                .AsQueryable();

            // Apply Governorate Filter
            if (filter.GovernorateId.HasValue)
            {
                query = query.Where(j => j.GovernorateId == filter.GovernorateId.Value);
                _logger.LogInformation("Filtering by Governorate ID: {GovernorateId}", filter.GovernorateId.Value);
            }

            // Apply Gender Filter
            if (filter.Gender.HasValue && filter.Gender.Value != PreferredGender.Any)
            {
                query = query.Where(j => j.Gender == filter.Gender.Value || j.Gender == PreferredGender.Any);
                _logger.LogInformation("Filtering by Gender: {Gender}", filter.Gender.Value);
            }

            // Apply Salary Range Filter
            if (filter.MinSalary.HasValue)
            {
                query = query.Where(j => j.Salary >= filter.MinSalary.Value);
                _logger.LogInformation("Filtering by MinSalary: {MinSalary}", filter.MinSalary.Value);
            }
            if (filter.MaxSalary.HasValue)
            {
                query = query.Where(j => j.Salary <= filter.MaxSalary.Value);
                _logger.LogInformation("Filtering by MaxSalary: {MaxSalary}", filter.MaxSalary.Value);
            }

            // Apply Working Hours Per Day Filter
            if (filter.MinWorkingHoursPerDay.HasValue)
            {
                query = query.Where(j => j.WorkingHoursPerDay >= filter.MinWorkingHoursPerDay.Value);
                _logger.LogInformation("Filtering by Min Working Hours Per Day: {Hours}", filter.MinWorkingHoursPerDay.Value);
            }
            if (filter.MaxWorkingHoursPerDay.HasValue)
            {
                query = query.Where(j => j.WorkingHoursPerDay <= filter.MaxWorkingHoursPerDay.Value);
                _logger.LogInformation("Filtering by Max Working Hours Per Day: {Hours}", filter.MaxWorkingHoursPerDay.Value);
            }

            // Apply Working Days Per Week Filter
            if (filter.MinWorkingDaysPerWeek.HasValue)
            {
                query = query.Where(j => j.WorkingDaysPerWeek >= filter.MinWorkingDaysPerWeek.Value);
                _logger.LogInformation("Filtering by Min Working Days Per Week: {Days}", filter.MinWorkingDaysPerWeek.Value);
            }
            if (filter.MaxWorkingDaysPerWeek.HasValue)
            {
                query = query.Where(j => j.WorkingDaysPerWeek <= filter.MaxWorkingDaysPerWeek.Value);
                _logger.LogInformation("Filtering by Max Working Days Per Week: {Days}", filter.MaxWorkingDaysPerWeek.Value);
            }

            // Apply Specific Work Days Bitmask Filter
            if (filter.SpecificWorkDays.HasValue)
            {
                query = query.Where(j => (j.WorkDays & filter.SpecificWorkDays.Value) == filter.SpecificWorkDays.Value);
                _logger.LogInformation("Filtering by Specific Work Days Bitmask: {Bitmask}", filter.SpecificWorkDays.Value);
            }

            // Apply Accommodation Filter
            if (filter.HasAccommodation.HasValue)
            {
                query = query.Where(j => j.HasAccommodation == filter.HasAccommodation.Value);
                _logger.LogInformation("Filtering by HasAccommodation: {HasAccommodation}", filter.HasAccommodation.Value);
            }

            // Apply Shift Type Filter
            if (filter.ShiftType.HasValue)
            {
                query = query.Where(j => j.ShiftType == filter.ShiftType.Value);
                _logger.LogInformation("Filtering by ShiftType: {ShiftType}", filter.ShiftType.Value);
            }

            // Apply Posted Within Days Filter
            if (filter.PostedWithinDays.HasValue)
            {
                var cutoffDate = DateTime.UtcNow.AddDays(-filter.PostedWithinDays.Value);
                query = query.Where(j => j.CreatedAt >= cutoffDate);
                _logger.LogInformation("Filtering by Posted Within {Days} days", filter.PostedWithinDays.Value);
            }

            // Apply Search Keyword Filter
            if (!string.IsNullOrWhiteSpace(filter.SearchKeyword))
            {
                var keyword = filter.SearchKeyword.Trim().ToLower();
                query = query.Where(j => j.JobTitle.ToLower().Contains(keyword) ||
                                        (j.Description != null && j.Description.ToLower().Contains(keyword)));
                _logger.LogInformation("Filtering by Search Keyword: {Keyword}", filter.SearchKeyword);
            }

            // Apply Employer Rating Filter
            if (filter.MinEmployerRating.HasValue)
            {
                query = query.Where(j => j.Employer != null && j.Employer.AverageRating >= (double)filter.MinEmployerRating.Value);
                _logger.LogInformation("Filtering by Min Employer Rating: {Rating}", filter.MinEmployerRating.Value);
            }

            // Get total count before pagination
            var totalCount = await query.CountAsync(cancellationToken);
            _logger.LogInformation("Total jobs matching filters: {TotalCount}", totalCount);

            // Apply Sorting
            query = ApplySorting(query, filter.SortBy, filter.SortOrder);

            // Apply Pagination
            var jobs = await query
                .AsSplitQuery()
                .Skip((filter.PageNumber - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(j => new JobSummaryResponse
                {
                    Id = j.Id,
                    JobTitle = j.JobTitle,
                    Salary = j.Salary,
                    GovernorateName = j.Governorate!.NameArabic,
                    NumberOfQuestions = j.Questions != null ? j.Questions.Count : 0,
                    NumberOfApplications = j.Applications != null ? j.Applications.Count : 0,
                    WorkingHoursPerDay = j.WorkingHoursPerDay,
                    WorkingDaysPerWeek = j.WorkingDaysPerWeek,
                    CreatedAt = j.CreatedAt,
                    IsUpdated = j.UpdatedAt != null,
                    Employer = new EmployerInfoResponse
                    {
                        Id = j.Employer!.Id,
                        Name = j.Employer.FirstName + " " + j.Employer.LastName,
                        ImageUrl = string.IsNullOrEmpty(j.Employer.ImageProfile) ? null : ImageProfileSettings.GetImageProfileUrl(j.Employer.ImageProfile),
                        Rate = j.Employer.AverageRating,
                        RateCount = j.Employer.TotalRatingsCount
                    }
                })
                .ToListAsync(cancellationToken);

            // Calculate pagination metadata
            var totalPages = (int)Math.Ceiling(totalCount / (double)filter.PageSize);

            var response = new PagedJobsResponse
            {
                Jobs = jobs,
                TotalCount = totalCount,
                PageNumber = filter.PageNumber,
                PageSize = filter.PageSize,
                TotalPages = totalPages,
                HasPreviousPage = filter.PageNumber > 1,
                HasNextPage = filter.PageNumber < totalPages
            };

            _logger.LogInformation("Successfully retrieved {JobCount} jobs for page {PageNumber} of {TotalPages}", jobs.Count, filter.PageNumber, totalPages);
            return Result.Success(response);
        }

        private IQueryable<Job> ApplySorting(IQueryable<Job> query, JobSortBy? sortBy, SortOrder sortOrder)
        {
            var isAscending = sortOrder == SortOrder.Ascending;

            return sortBy switch
            {
                JobSortBy.Salary => isAscending
                    ? query.OrderBy(j => j.Salary).ThenByDescending(j => j.CreatedAt)
                    : query.OrderByDescending(j => j.Salary).ThenByDescending(j => j.CreatedAt),

                JobSortBy.Date => isAscending
                    ? query.OrderBy(j => j.CreatedAt)
                    : query.OrderByDescending(j => j.CreatedAt),

                JobSortBy.Rating => isAscending
                    ? query.OrderBy(j => j.Employer != null ? j.Employer.AverageRating : 0).ThenByDescending(j => j.CreatedAt)
                    : query.OrderByDescending(j => j.Employer != null ? j.Employer.AverageRating : 0).ThenByDescending(j => j.CreatedAt),

                _ => query.OrderByDescending(j => j.CreatedAt) // Default: newest first
            };
        }
        public async Task<Result<int>> GetLastJobIdForEmployerAsync(string employerId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Retrieving last job ID for employer {EmployerId}", employerId);

            var lastJob = await _context.Jobs
                .Where(j => j.EmployerId == employerId)
                .OrderByDescending(j => j.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (lastJob is null)
            {
                _logger.LogWarning("No jobs found for employer {EmployerId}", employerId);
                return Result.Failure<int>(JobErrors.NoJobsForEmployer);
            }

            _logger.LogInformation("Successfully retrieved last job ID {JobId} for employer {EmployerId}", lastJob.Id, employerId);
            return Result.Success(lastJob.Id);
        }

        public async Task<Result> UpdateJobAsync(string employerId, int jobId, JobRequest request, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Employer {EmployerId} attempting to update job {JobId}", employerId, jobId);

            // Retrieve job with applications
            var job = await _context.Jobs
                .FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);

            if (job is null)
            {
                _logger.LogWarning("Update failed: Job with ID {JobId} not found", jobId);
                return Result.Failure(JobErrors.JobNotFound);
            }

            // Check if employer owns the job
            if (job.EmployerId != employerId)
            {
                _logger.LogWarning("Update failed: Employer {EmployerId} does not own job {JobId}", employerId, jobId);
                return Result.Failure(JobErrors.JobNotOwnedByEmployer);
            }

            // Check if job has any applications with Applied status
            var hasAppliedApplications = await _context.Applications.AnyAsync(a => a.JobId == jobId && a.Status == ApplicationStatus.Applied, cancellationToken);
            if (hasAppliedApplications)
            {
                _logger.LogWarning("Update failed: Job {JobId} has applications with Applied status", jobId);
                return Result.Failure(JobErrors.JobCannotBeUpdated);
            }

            // Validate governorate
            var isValidGovernorate = await _context.Governorates.AnyAsync(g => g.Id == request.GovernorateId, cancellationToken);
            if (!isValidGovernorate)
            {
                _logger.LogWarning("Update failed: Invalid governorate ID: {GovernorateId}", request.GovernorateId);
                return Result.Failure(JobErrors.InvalidGovernorate);
            }

            // Update job fields
            job.JobTitle = request.JobTitle;
            job.Salary = request.Salary;
            job.HasAccommodation = request.HasAccommodation;
            job.WorkDays = request.WorkDays;
            job.GovernorateId = request.GovernorateId;
            job.Gender = request.Gender;
            job.ShiftStartTime = request.ShiftStartTime;
            job.ShiftEndTime = request.ShiftEndTime;
            job.Address = request.Address;
            job.Description = request.Description;
            job.Experience = request.Experience;
            
            // Recalculate derived fields
            job.WorkingDaysPerWeek = CalculateWorkingDayPerWeek(request.WorkDays);
            job.WorkingHoursPerDay = CalculateShiftDurationHours(request.ShiftStartTime, request.ShiftEndTime);
            job.ShiftType = request.ShiftStartTime.Hour < 12 ? ShiftType.Morning : ShiftType.Night;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Successfully updated job {JobId} by employer {EmployerId}", jobId, employerId);
            return Result.Success();
        }
    }
}