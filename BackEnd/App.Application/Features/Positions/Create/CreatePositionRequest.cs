namespace App.Application.Features.Positions.Create
{
    public record CreatePositionRequest( Guid Id,string Name,Guid DepartmentId,Guid? ManagerPositionId,bool IsDeleted,DateTime CreatedAt,DateTime? UpdatedAt);
}