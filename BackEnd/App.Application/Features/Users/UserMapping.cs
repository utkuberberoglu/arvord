using App.Application.Features.Departments;
using App.Application.Features.Departments.Dto;
using App.Application.Features.Positions;
using App.Application.Features.Positions.Dto;
using App.Application.Features.Users.Create;
using App.Application.Features.Users.Dto;
using App.Domain.Entities;

namespace App.Application.Features.Users
{
    /// <summary>
    /// The User endpoints' mapping, written by hand (AutoMapper was removed, 2026-10-30): a row to its DTOs, a create
    /// request to a new row (an update goes through OrganizationService). It copies what AutoMapper copied: every field of
    /// the same name, an empty value as its type's default, a navigation that was not loaded as null.
    /// </summary>
    public static class UserMapping
    {
        public static UserDto ToUserDto(this User x) => new()
        {
            Id = x.Id,
            Email = x.Email,
            FirstName = x.Firstname,
            LastName = x.Lastname,
            PositionId = x.Positionid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default
        };

        public static UserWithDepartmentsDto ToUserWithDepartmentsDto(this User x) => new()
        {
            Id = x.Id,
            Email = x.Email,
            FirstName = x.Firstname,
            LastName = x.Lastname,
            PositionId = x.Positionid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default,
            Departments = x.Departments.Select(d => d.ToDepartmentDto()).ToList()
        };

        public static UserWithPositionDto ToUserWithPositionDto(this User x) => new()
        {
            Id = x.Id,
            Email = x.Email,
            FirstName = x.Firstname,
            LastName = x.Lastname,
            PositionId = x.Positionid ?? Guid.Empty,
            IsDeleted = x.Isdeleted,
            CreatedAt = x.Createdat,
            UpdatedAt = x.Updatedat ?? default,
            Position = x.Position?.ToPositionDto()!
        };

        public static User ToUser(this CreateUserRequest r) => new()
        {
            Id = r.Id,
            Email = r.Email,
            Firstname = r.FirstName,
            Lastname = r.LastName,
            Positionid = r.PositionId,
            Isdeleted = r.IsDeleted,
            Createdat = r.CreatedAt,
            Updatedat = r.UpdatedAt
        };
    }
}
