using App.Application.Features.Departments;
using App.Application.Features.Departments.Dto;
using App.Application.Features.Positions.Create;
using App.Application.Features.Positions.Dto;
using App.Application.Features.Users;
using App.Application.Features.Users.Dto;
using App.Domain.Entities;

namespace App.Application.Features.Positions
{
    /// <summary>
    /// The Position endpoints' mapping, written by hand (AutoMapper was removed, 2026-10-30): a row to its DTOs, a create
    /// request to a new row (an update goes through OrganizationService). It copies what AutoMapper copied: every field of
    /// the same name, an empty value as its type's default, a navigation that was not loaded as null.
    /// </summary>
    public static class PositionMapping
    {
        public static PositionDto ToPositionDto(this Position x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            DepartmentId = x.Departmentid,
            ManagerPositionId = x.Managerpositionid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default
        };

        public static PositionWithDepartmentDto ToPositionWithDepartmentDto(this Position x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            DepartmentId = x.Departmentid,
            ManagerPositionId = x.Managerpositionid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default,
            Department = x.Department?.ToDepartmentDto()!
        };

        public static PositionWithInverseManagerPositionNavigationDto ToPositionWithInverseManagerPositionNavigationDto(this Position x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            DepartmentId = x.Departmentid,
            ManagerPositionId = x.Managerpositionid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default,
            InverseManagerPositionNavigation = x.InverseManagerPositionNavigation.Select(p => p.ToPositionDto()).ToList()
        };

        public static PositionWithManagerPositionIdNavigationDto ToPositionWithManagerPositionIdNavigationDto(this Position x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            DepartmentId = x.Departmentid,
            ManagerPositionId = x.Managerpositionid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default,
            ManagerPositionIdNavigation = x.ManagerPositionIdNavigation?.ToPositionDto()!
        };

        public static PositionWithUsersDto ToPositionWithUsersDto(this Position x) => new()
        {
            Id = x.Id,
            Name = x.Name,
            DepartmentId = x.Departmentid,
            ManagerPositionId = x.Managerpositionid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default,
            Users = x.Users.Select(u => u.ToUserDto()).ToList()
        };

        public static Position ToPosition(this CreatePositionRequest r) => new()
        {
            Id = r.Id,
            Name = r.Name,
            Departmentid = r.DepartmentId,
            Managerpositionid = r.ManagerPositionId,
            Isdeleted = r.IsDeleted,
            Createdat = r.CreatedAt,
            Updatedat = r.UpdatedAt
        };
    }
}
