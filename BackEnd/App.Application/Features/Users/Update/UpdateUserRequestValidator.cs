using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Application.Features.Users.Update
{
    public record UpdateUserRequestValidator( string Email,string FirstName,string LastName,Guid PositionId,bool IsDeleted,DateTime CreatedAt,DateTime UpdatedAt);
}