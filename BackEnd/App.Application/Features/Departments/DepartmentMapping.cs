using App.Application.Features.Departments.Create;
using App.Application.Features.Departments.Dto;
using App.Application.Features.Positions;
using App.Application.Features.Positions.Dto;
using App.Application.Features.Users;
using App.Application.Features.Users.Dto;
using App.Domain.Entities;

namespace App.Application.Features.Departments
{
    /// <summary>
    /// The Department endpoints' mapping, written by hand (AutoMapper was removed, 2026-10-30): a row to its DTOs, a create
    /// request to a new row (an update goes through OrganizationService). It copies what AutoMapper copied: every field of
    /// the same name, an empty value as its type's default, a navigation that was not loaded as null.
    /// </summary>
    public static class DepartmentMapping
    {
        public static DepartmentDto ToDepartmentDto(this Department x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            ParentDepartmentId = x.Parentdepartmentid ?? Guid.Empty,
            ManagerUserId = x.Manageruserid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default
        };

        public static DepartmentWithUserDto ToDepartmentWithUserDto(this Department x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            ParentDepartmentId = x.Parentdepartmentid ?? Guid.Empty,
            ManagerUserId = x.Manageruserid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default,
            User = x.User?.ToUserDto()!
        };

        public static DepartmentWithInverseParentDepartmentNavigationDto ToDepartmentWithInverseParentDepartmentNavigationDto(this Department x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            ParentDepartmentId = x.Parentdepartmentid ?? Guid.Empty,
            ManagerUserId = x.Manageruserid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default,
            InverseParentDepartmentNavigation = x.InverseParentDepartmentNavigation.Select(d => d.ToDepartmentDto()).ToList()
        };

        public static DepartmentWithParentDepartmentIdNavigationDto ToDepartmentWithParentDepartmentIdNavigationDto(this Department x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            ParentDepartmentId = x.Parentdepartmentid ?? Guid.Empty,
            ManagerUserId = x.Manageruserid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default,
            ParentDepartmentIdNavigation = x.ParentDepartmentIdNavigation?.ToDepartmentDto()!
        };

        public static DepartmentWithPositionsDto ToDepartmentWithPositionsDto(this Department x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            ParentDepartmentId = x.Parentdepartmentid ?? Guid.Empty,
            ManagerUserId = x.Manageruserid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default,
            Positions = x.Positions.Select(p => p.ToPositionDto()).ToList()
        };

        public static Department ToDepartment(this CreateDepartmentRequest r) => new()
        {
            Id = r.Id,
            Name = r.Name,
            Parentdepartmentid = r.ParentDepartmentId,
            Manageruserid = r.ManagerUserId,
            Isdeleted = r.IsDeleted,
            Createdat = r.CreatedAt,
            Updatedat = r.UpdatedAt
        };
    }
}
