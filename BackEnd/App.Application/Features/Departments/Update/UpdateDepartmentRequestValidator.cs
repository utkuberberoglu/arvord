using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Application.Features.Departments.Update
{
    public record UpdateDepartmentRequestValidator( string Name,Guid ParentDepartmentId,Guid ManagerUserId,bool IsDeleted,DateTime CreatedAt,DateTime UpdatedAt);
}