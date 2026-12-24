using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using App.Application.Features.Positions.Dto;
using System.Threading.Tasks;

namespace App.Application.Features.Users.Dto
{
    public record UserWithPositionDto{

        public Guid Id { get; set; }
        public string Email { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public Guid PositionId { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public PositionDto Position { get; set; }
 }
}
