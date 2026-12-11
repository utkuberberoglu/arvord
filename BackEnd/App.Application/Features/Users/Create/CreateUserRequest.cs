namespace App.Application.Features.Users.Create
{
    public record CreateUserRequest( Guid Id,string Email,string FirstName,string LastName,Guid? PositionId,bool IsDeleted,DateTime CreatedAt,DateTime? UpdatedAt);
}