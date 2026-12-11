namespace App.Application.Features.Departments.Create
{
    public record CreateDepartmentRequest( Guid Id,string Name,Guid? ParentDepartmentId,Guid? ManagerUserId,bool IsDeleted,DateTime CreatedAt,DateTime? UpdatedAt);
}