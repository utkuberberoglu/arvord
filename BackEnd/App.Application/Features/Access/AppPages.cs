namespace App.Application.Features.Access
{
    /// <summary>
    /// The menu's pages and the permission each needs (null: everyone) - the one place for it (user decision
    /// 2026-10-05). The menu (GET api/Me → MeDto.Pages) and the guards ([RequirePage] on the controllers) both read
    /// it, so a page shown in the menu is a page that opens. Home and the Processes group are not here: Home is
    /// everyone's, the Processes group is the caller's processes (MeDto.Processes).
    /// </summary>
    public static class AppPages
    {
        public const string Search = "search";
        public const string Organization = "organization";
        public const string Delegations = "delegations";
        public const string BusinessCalendar = "business-calendar";
        public const string CompanySettings = "company-settings";
        public const string Design = "design";
        public const string ProcessMonitor = "process-monitor";
        public const string Permissions = "permissions";
        public const string Audit = "audit";
        public const string TicketSettings = "ticket-settings";
        public const string Assistant = "assistant";
        public const string Files = "files";
        public const string Projects = "projects";
        public const string Chat = "chat";

        public static readonly IReadOnlyList<(string Key, string? Permission)> All =
        [
            (Chat, null),                                   // everyone's; what they see in it is ChannelAccess's
            (Search, null),
            (Projects, PermissionCodes.ProjectBrowse),      // the work tracker: MeService adds the code when a project is theirs to see or to create
            (Organization, PermissionCodes.Admin),
            (Delegations, PermissionCodes.Admin),           // everyone's delegations; one's own are on Home
            (BusinessCalendar, PermissionCodes.Admin),      // the company's working week, holidays and time zone
            (CompanySettings, PermissionCodes.Admin),       // the company's settings: the language every screen shows
            (Design, PermissionCodes.WorkflowDesign),       // any process: MeService adds the code when one is designable
            (ProcessMonitor, PermissionCodes.Admin),
            (Permissions, PermissionCodes.ProjectAdmin),   // MeService adds the code when a project is theirs to administer; the service shows only theirs to a non-admin
            (Audit, PermissionCodes.Admin),                 // who changed what in the administration
            (TicketSettings, PermissionCodes.Admin),        // Work tracking: the definitions every project shares, the workflow templates
            (Assistant, PermissionCodes.Admin),             // the assistant's computers: connect one, choose its model, switch it on or off
            (Files, PermissionCodes.Admin),                 // the files the product keeps: check that every one is there and unchanged
        ];

        /// <summary>The permission the page needs (null: everyone).</summary>
        public static string? PermissionOf(string key) =>
            All.Any(p => p.Key == key) ? All.First(p => p.Key == key).Permission
                : throw new ArgumentException($"Unknown page \"{key}\".", nameof(key));

        /// <summary>The pages a person with these general codes may open, in menu order.</summary>
        public static List<string> OpenFor(IReadOnlyCollection<string> codes) =>
            All.Where(p => p.Permission is null || codes.Contains(p.Permission)).Select(p => p.Key).ToList();
    }
}
