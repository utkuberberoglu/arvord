using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using App.Application.Features.Users.Dto;
using System.Threading.Tasks;

namespace App.Application.Features.Positions.Dto
{
    public record PositionWithUsersDto{

        public Guid Id { get; set; }
        public string Name { get; set; }
        public Guid? DepartmentId { get; set; }
        public Guid ManagerPositionId { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<UserDto> Users { get; set; }
 }
}
