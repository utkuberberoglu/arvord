using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using App.Application.Features.Users.Dto;
using System.Threading.Tasks;

namespace App.Application.Features.Departments.Dto
{
    public record DepartmentWithUserDto{

        public Guid Id { get; set; }
        public string Name { get; set; }
        public Guid ParentDepartmentId { get; set; }
        public Guid ManagerUserId { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public UserDto User { get; set; }
 }
}
