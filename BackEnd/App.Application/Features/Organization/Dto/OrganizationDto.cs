namespace App.Application.Features.Organization.Dto
{
    /// <summary>
    /// Snapshot of the organization for the organization screen. Flat lists keyed by id, deleted rows
    /// included (IsDeleted) so the lists can show them; references to deleted rows are null.
    /// InChart is computed here (never stored): the chart draws exactly the rows that have it.
    /// </summary>
    public record OrganizationDto
    {
        public List<OrgDepartmentDto> Departments { get; set; } = new();
        public List<OrgPositionDto> Positions { get; set; } = new();
        public List<OrgUserDto> Users { get; set; } = new();
    }

    public record OrgDepartmentDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public Guid? ParentDepartmentId { get; set; }
        public Guid? ManagerUserId { get; set; }
        /// <summary>The single top department of the chart: cannot be deleted or taken out.</summary>
        public bool IsRoot { get; set; }
        public bool IsDeleted { get; set; }
        public bool InChart { get; set; }
        public int PositionCount { get; set; }
        public int UserCount { get; set; }
    }

    public record OrgPositionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public Guid? DepartmentId { get; set; }
        public Guid? ManagerPositionId { get; set; }
        public bool IsDeleted { get; set; }
        public bool InChart { get; set; }
        /// <summary>The Administrator position: whoever sits in it is an administrator; it cannot be deleted or taken out.</summary>
        public bool IsAdministrator { get; set; }
    }

    /// <summary>A user's department is not stored; it comes from the position.</summary>
    public record OrgUserDto
    {
        public Guid Id { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public Guid? PositionId { get; set; }
        /// <summary>Has the "admin" permission (from any level); shown with the rank mark.</summary>
        public bool IsAdmin { get; set; }
        public bool IsDeleted { get; set; }
        public bool InChart { get; set; }
    }
}
