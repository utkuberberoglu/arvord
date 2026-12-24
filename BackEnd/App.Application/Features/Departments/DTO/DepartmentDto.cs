namespace App.Application.Features.Departments.Dto
{
    public record DepartmentDto{

        public Guid Id { get; set; }
        public string Name { get; set; }
        public Guid ParentDepartmentId { get; set; }
        public Guid ManagerUserId { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
}
}