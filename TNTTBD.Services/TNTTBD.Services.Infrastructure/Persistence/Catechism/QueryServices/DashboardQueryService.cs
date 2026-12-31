using Microsoft.EntityFrameworkCore;
using TNTTBD.Services.Application.Dashboard;
using TNTTBD.Services.Application.Dashboard.DTOs;
using TNTTBD.Services.Application.Dashboard.Interfaces;
using TNTTBD.Services.Domain.Enums;
using TNTTBD.Services.Domain.ValueObjects;
using TNTTBD.Services.Infrastructure.Persistence.Catechism.Entities;

namespace TNTTBD.Services.Infrastructure.Persistence.Catechism.QueryServices;

public class DashboardQueryService : IDashboardQueryService
{
    private readonly CatechismDbContext _context;

    public DashboardQueryService(CatechismDbContext context)
    {
        _context = context;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(Guid userId, DateOnly today, CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Role, u.CatechistId, u.EucharisticYouthId, u.ContactId })
            .FirstOrDefaultAsync(cancellationToken);

        var result = new DashboardSummaryDto();
        if (user == null) return result;

        var caller = new CelebrationCaller(user.Role, user.CatechistId, user.EucharisticYouthId, user.ContactId);

        CatechismYearEntity? latestYear = await _context.CatechismYears
            .AsNoTracking()
            .OrderByDescending(y => y.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestYear == null)
        {
            result.Celebrations = await GetCelebrationsAsync(caller, today, cancellationToken);
            return result;
        }

        result.CurrentYearTitle = $"{latestYear.StartDate.Year} - {latestYear.EndDate.Year}";
        result.CurrentYearTheme = string.IsNullOrWhiteSpace(latestYear.Theme) ? null : latestYear.Theme.Trim();

        // Classes relevant to the caller, resolved by role
        var myClassIds = new List<Guid>();

        if ((user.Role == UserRole.Catechist || user.Role == UserRole.Admin) && user.CatechistId.HasValue)
        {
            myClassIds = await _context.CatechismClassCatechists
                .AsNoTracking()
                .Where(cc => cc.CatechistId == user.CatechistId.Value
                    && cc.Status == EnrollmentStatus.Active
                    && cc.CatechismClass.CatechismYearId == latestYear.Id)
                .Select(cc => cc.CatechismClassId)
                .ToListAsync(cancellationToken);
        }
        else if (user.EucharisticYouthId.HasValue)
        {
            myClassIds = await _context.CatechismClassEucharisticYouths
                .AsNoTracking()
                .Where(cy => cy.EucharisticYouthId == user.EucharisticYouthId.Value
                    && cy.Status == EnrollmentStatus.Active
                    && cy.CatechismClass.CatechismYearId == latestYear.Id)
                .Select(cy => cy.CatechismClassId)
                .ToListAsync(cancellationToken);
        }

        if (myClassIds.Count > 0)
        {
            result.MyClasses = await _context.CatechismClasses
                .AsNoTracking()
                .Where(c => myClassIds.Contains(c.Id))
                .Select(c => new DashboardClassDto { Id = c.Id, ClassName = c.ClassName })
                .ToListAsync(cancellationToken);
        }

        if (user.Role == UserRole.Admin || user.Role == UserRole.Catechist)
        {
            int youthCount = await _context.CatechismClassEucharisticYouths
                .AsNoTracking()
                .Where(cy => (cy.Status == EnrollmentStatus.Active || cy.Status == EnrollmentStatus.Pending || cy.Status == EnrollmentStatus.Completed)
                    && cy.CatechismClass.CatechismYearId == latestYear.Id)
                .Select(cy => cy.EucharisticYouthId)
                .Distinct()
                .CountAsync(cancellationToken);
            result.Totals = new DashboardTotalsDto
            {
                Youth = youthCount,
                Catechists = await _context.Catechists.CountAsync(cancellationToken),
                Classes = await _context.CatechismClasses.Where(c => c.CatechismYearId == latestYear.Id).CountAsync(cancellationToken),
                Years = await _context.CatechismYears.CountAsync(cancellationToken),
            };
        }

        result.Celebrations = await GetCelebrationsAsync(caller, today, cancellationToken);

        return result;
    }

    private sealed record CelebrationCaller(UserRole Role, Guid? CatechistId, Guid? EucharisticYouthId, Guid? ContactId);

    private sealed record CelebrationMember(
        Guid Id,
        CelebrationMemberType MemberType,
        FullName FullName,
        DateOnly? DateOfBirth,
        List<PatronSaint> PatronSaints,
        string? ClassName);

    /// <summary>
    /// Catechists/admins: all catechists + youth actively enrolled in classes they are actively assigned to.
    /// Youth: self only. Contacts: linked youths, excluding godparent links.
    /// </summary>
    private async Task<List<DashboardCelebrationDto>> GetCelebrationsAsync(
        CelebrationCaller caller,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var members = new List<CelebrationMember>();
        var months = Enumerable.Range(0, 7)
            .Select(i => today.AddDays(i).Month)
            .Distinct()
            .ToArray();

        if (caller.Role == UserRole.Catechist || caller.Role == UserRole.Admin)
        {
            var catechists = await _context.Catechists
                .AsNoTracking()
                .Where(c => (c.DateOfBirth.HasValue && months.Contains(c.DateOfBirth.Value.Month))
                    || c.PatronSaints.Any(patronSaint => months.Contains(patronSaint.Month)))
                .Select(c => new
                {
                    c.Id,
                    c.FullName,
                    c.DateOfBirth,
                    PatronSaints = c.PatronSaints.Select(p => new { p.SaintName, p.Day, p.Month }).ToList(),
                })
                .ToListAsync(cancellationToken);

            members.AddRange(catechists.Select(c => new CelebrationMember(
                c.Id,
                CelebrationMemberType.Catechist,
                c.FullName,
                c.DateOfBirth,
                c.PatronSaints.Select(p => new PatronSaint(p.SaintName, p.Day, p.Month)).ToList(),
                null)));

            if (caller.CatechistId.HasValue)
            {
                // Assignment status is the source of truth (admin-maintained); no catechism year filter.
                var assignedClassIds = _context.CatechismClassCatechists
                    .Where(cc => cc.CatechistId == caller.CatechistId.Value && cc.Status == EnrollmentStatus.Active)
                    .Select(cc => cc.CatechismClassId);

                var enrollments = await _context.CatechismClassEucharisticYouths
                    .AsNoTracking()
                    .Where(cy => assignedClassIds.Contains(cy.CatechismClassId) && cy.Status == EnrollmentStatus.Active)
                    .Select(cy => new { cy.EucharisticYouthId, cy.CatechismClass.ClassName })
                    .ToListAsync(cancellationToken);

                var classNameByYouth = enrollments
                    .GroupBy(e => e.EucharisticYouthId)
                    .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(e => e.ClassName).Distinct()));

                members.AddRange(await LoadYouthsAsync(classNameByYouth.Keys.ToList(), classNameByYouth, months, cancellationToken));
            }
        }
        else if (caller.Role == UserRole.EucharisticYouth && caller.EucharisticYouthId.HasValue)
        {
            members.AddRange(await LoadYouthsAsync([caller.EucharisticYouthId.Value], null, months, cancellationToken));
        }
        else if (caller.Role == UserRole.EucharisticYouthContact && caller.ContactId.HasValue)
        {
            var youthIds = await _context.EucharisticYouthContacts
                .AsNoTracking()
                .Where(yc => yc.ContactId == caller.ContactId.Value
                    && yc.ContactRelationType != ContactRelationType.Godparent)
                .Select(yc => yc.EucharisticYouthId)
                .Distinct()
                .ToListAsync(cancellationToken);

            members.AddRange(await LoadYouthsAsync(youthIds, null, months, cancellationToken));
        }

        var celebrations = new List<DashboardCelebrationDto>();
        foreach (CelebrationMember member in members)
        {
            bool isSelf = member.MemberType == CelebrationMemberType.Catechist
                ? caller.CatechistId == member.Id
                : caller.EucharisticYouthId == member.Id;

            if (member.DateOfBirth is DateOnly dob)
            {
                DateOnly? date = CelebrationCalendar.OccurrenceWithin(dob.Month, dob.Day, today);
                if (date.HasValue)
                {
                    celebrations.Add(Create(member, CelebrationType.Birthday, null, date.Value, today, isSelf));
                }
            }

            foreach (PatronSaint saint in member.PatronSaints.DistinctBy(s => (s.SaintName, s.Day, s.Month)))
            {
                DateOnly? date = CelebrationCalendar.OccurrenceWithin(saint.Month, saint.Day, today);
                if (date.HasValue)
                {
                    celebrations.Add(Create(member, CelebrationType.PatronSaint, saint.SaintName, date.Value, today, isSelf));
                }
            }
        }

        return celebrations
            .OrderBy(c => c.Date)
            .ThenBy(c => c.CelebrationType)
            .ThenBy(c => c.FullName.GivenName)
            .ThenBy(c => c.FullName.FamilyName)
            .ToList();
    }

    private async Task<List<CelebrationMember>> LoadYouthsAsync(
        List<Guid> youthIds,
        Dictionary<Guid, string>? classNameByYouth,
        int[] months,
        CancellationToken cancellationToken)
    {
        if (youthIds.Count == 0) return [];

        var youths = await _context.EucharisticYouths
            .AsNoTracking()
            .Where(y => youthIds.Contains(y.Id))
            .Where(y => (y.DateOfBirth.HasValue && months.Contains(y.DateOfBirth.Value.Month))
                || y.PatronSaints.Any(p => months.Contains(p.Month)))
            .Select(y => new
            {
                y.Id,
                y.FullName,
                y.DateOfBirth,
                PatronSaints = y.PatronSaints.Select(p => new { p.SaintName, p.Day, p.Month }).ToList(),
            })
            .ToListAsync(cancellationToken);

        return youths
            .Select(y => new CelebrationMember(
                y.Id,
                CelebrationMemberType.EucharisticYouth,
                y.FullName,
                y.DateOfBirth,
                y.PatronSaints.Select(p => new PatronSaint(p.SaintName, p.Day, p.Month)).ToList(),
                classNameByYouth != null && classNameByYouth.TryGetValue(y.Id, out string? className) ? className : null))
            .ToList();
    }

    private static DashboardCelebrationDto Create(
        CelebrationMember member,
        CelebrationType type,
        string? saintName,
        DateOnly date,
        DateOnly today,
        bool isSelf)
    {
        return new DashboardCelebrationDto
        {
            MemberId = member.Id,
            MemberType = member.MemberType,
            FullName = member.FullName,
            CelebrationType = type,
            SaintName = saintName,
            Date = date,
            IsToday = date == today,
            IsSelf = isSelf,
            ClassName = member.ClassName,
        };
    }
}
