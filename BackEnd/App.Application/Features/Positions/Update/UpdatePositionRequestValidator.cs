using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Application.Features.Positions.Update
{
    public record UpdatePositionRequestValidator( string Name,Guid DepartmentId,Guid ManagerPositionId,bool IsDeleted,DateTime CreatedAt,DateTime UpdatedAt);
}