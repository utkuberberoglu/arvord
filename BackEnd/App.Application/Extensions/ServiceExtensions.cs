using App.Application.Features.Pages;
using App.Application.Features.PageDesigner;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.Dashboard;
using App.Application.Features.DataLists;
using App.Application.Features.ProcessGroups;
using App.Application.Features.Files;
using App.Application.Features.Reports;
using App.Application.Features.Delegations;
using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.Processes;
using App.Application.Features.ProcessStart;
using App.Application.Features.ProcessMonitor;
using App.Application.Features.Tasks;
using App.Application.Features.InstanceFlow;
using App.Application.Features.Organization;
using App.Application.Features.Departments;
using App.Application.Features.Positions;
using App.Application.Features.TemplateWorkflows;
using App.Application.Features.TemplateWorkflowStepActions;
using App.Application.Features.TemplateWorkflowSteps;
using App.Application.Features.TemplateWorkflowTransitions;
using App.Application.Features.Users;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using App.Application.Features.Versions;
using App.Application.Features.Search;

namespace App.Services.Extensions
{
    public static class ServiceExtensions
    {
        public static IServiceCollection AddServices(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddScoped<IDepartmentService,DepartmentService>();
            services.AddScoped<IPositionService,PositionService>();
            services.AddScoped<ITemplateWorkflowService,TemplateWorkflowService>();
            services.AddScoped<ITemplateWorkflowStepActionService,TemplateWorkflowStepActionService>();
            services.AddScoped<ITemplateWorkflowStepService,TemplateWorkflowStepService>();
            services.AddScoped<ITemplateWorkflowTransitionService,TemplateWorkflowTransitionService>();
            services.AddScoped<IUserService,UserService>();
            // Read caches shared by the requests (performance review, 2026-10-29): told by the saves what changed.
            services.AddSingleton<App.Application.Features.Caching.IDataChanges, App.Application.Features.Caching.DataChanges>();
            services.AddSingleton<App.Application.Features.Caching.OrganizationCopy>();
            services.AddSingleton<App.Application.Features.Caching.OpenTasksCopy>();
            services.AddSingleton<App.Application.Features.Versions.ParsedVersions>();
            services.AddScoped<App.Application.Features.Caching.IOrganizationRows, App.Application.Features.Caching.OrganizationRowsReader>();
            services.AddScoped<IAssigneeResolver,AssigneeResolver>();
            services.AddScoped<IStartAccess,StartAccess>();
            services.AddScoped<IStepDelegationsService,StepDelegationsService>();
            services.AddScoped<IAssignmentLists,AssignmentLists>();
            services.AddScoped<IStepTimers,StepTimers>();
            services.AddScoped<ISubProcessSteps, SubProcessSteps>();
            services.AddScoped<IStartSchedules,StartSchedules>();
            services.AddScoped<App.Application.Features.Audit.IAuditService,App.Application.Features.Audit.AuditService>();
            services.AddScoped<IPermissionResolver,PermissionResolver>();
            services.AddScoped<IAdminGuard,AdminGuard>();
            services.AddScoped<IDesignAccess,DesignAccess>();
            services.AddScoped<IPermissionsService,PermissionsService>();
            services.AddScoped<IRequestAccess,RequestAccess>();
            services.AddScoped<IDesignVersions,DesignVersions>();
            services.AddScoped<IVersionAdminService,VersionAdminService>();
            services.AddScoped<ISearchService,SearchService>();
            services.AddScoped<IMeService,MeService>();
            services.AddScoped<IDataListService,DataListService>();
            services.AddScoped<IProcessGroupsService,ProcessGroupsService>();
            // Work tracking (projects and their tickets): the access rule, the one gate that writes a ticket, the screens.
            services.AddScoped<App.Application.Features.Projects.IProjectAccess,App.Application.Features.Projects.ProjectAccess>();
            services.AddScoped<App.Application.Features.Projects.ITicketBook,App.Application.Features.Projects.TicketBook>();
            services.AddScoped<App.Application.Features.Projects.IProjectsService,App.Application.Features.Projects.ProjectsService>();
            services.AddScoped<App.Application.Features.Projects.IBoardService,App.Application.Features.Projects.BoardService>();
            services.AddScoped<App.Application.Features.Projects.IBacklogService,App.Application.Features.Projects.BacklogService>();
            services.AddScoped<App.Application.Features.Projects.ITicketService,App.Application.Features.Projects.TicketService>();
            services.AddScoped<App.Application.Features.Projects.ITicketMentions,App.Application.Features.Projects.TicketMentions>();
            services.AddScoped<App.Application.Features.Projects.ITicketWorkflowBook,App.Application.Features.Projects.TicketWorkflowBook>();
            services.AddScoped<App.Application.Features.Projects.ITicketMoveRights, App.Application.Features.Projects.TicketMoveRights>();
            services.AddScoped<App.Application.Features.Projects.ITicketListService,App.Application.Features.Projects.TicketListService>();
            services.AddScoped<App.Application.Features.Projects.ITicketParts,App.Application.Features.Projects.TicketParts>();
            services.AddScoped<App.Application.Features.Projects.IProjectSettingsService,App.Application.Features.Projects.ProjectSettingsService>();
            services.AddScoped<App.Application.Features.Projects.ITicketSettingsService,App.Application.Features.Projects.TicketSettingsService>();
            services.AddScoped<App.Application.Features.Projects.ITicketSearchText,App.Application.Features.Projects.TicketSearchText>();
            services.AddScoped<App.Application.Features.Projects.ITicketNews,App.Application.Features.Projects.TicketNews>();
            services.AddScoped<App.Application.Features.Projects.IProjectSetup,App.Application.Features.Projects.ProjectSetup>();
            services.AddScoped<App.Application.Features.Projects.IProjectPermissionsService,App.Application.Features.Projects.ProjectPermissionsService>();
            services.AddScoped<App.Application.Features.Projects.IProjectReleasesService,App.Application.Features.Projects.ProjectReleasesService>();
            services.AddScoped<App.Application.Features.Projects.IProjectFiltersService,App.Application.Features.Projects.ProjectFiltersService>();
            services.AddScoped<App.Application.Features.Projects.ITicketBulkService,App.Application.Features.Projects.TicketBulkService>();
            services.AddScoped<App.Application.Features.Projects.ISprintReportService,App.Application.Features.Projects.SprintReportService>();
            services.AddScoped<App.Application.Features.Projects.IProjectReportsService, App.Application.Features.Projects.ProjectReportsService>();
            services.AddScoped<App.Application.Features.CodeHosts.ICodeHostService, App.Application.Features.CodeHosts.CodeHostService>();
            services.AddScoped<App.Application.Features.CodeHosts.ICodeDevelopment, App.Application.Features.CodeHosts.CodeDevelopment>();
            // Notifications (a ticket given, a mention, a comment): who hears what, and the inbox worked out from the tickets.
            services.AddScoped<App.Application.Features.Notifications.ITicketNotices,App.Application.Features.Notifications.TicketNotices>();
            services.AddScoped<App.Application.Features.Notifications.INotificationService,App.Application.Features.Notifications.NotificationService>();
            services.AddScoped<App.Application.Features.Realtime.IRealtimeService,App.Application.Features.Realtime.RealtimeService>();
            services.AddScoped<App.Application.Features.Chat.IChannelAccess,App.Application.Features.Chat.ChannelAccess>();
            services.AddScoped<App.Application.Features.Chat.IChannelBook,App.Application.Features.Chat.ChannelBook>();
            services.AddScoped<App.Application.Features.Chat.IChatService,App.Application.Features.Chat.ChatService>();
            services.AddScoped<App.Application.Features.Meetings.IMeetingBook,App.Application.Features.Meetings.MeetingBook>();
            services.AddScoped<App.Application.Features.Meetings.IMeetingService,App.Application.Features.Meetings.MeetingService>();
            // The meetings' doors (locked, knocking, let in): this server's memory, like the meetings themselves.
            services.AddSingleton<App.Application.Features.Meetings.MeetingDoor>();
            // Sign-in (user decision 2026-10-27): our own password hashing, two-step codes and lockout; the tokens, the
            // password key and the attempts' limit are the API's (WebApp.API/Extensions).
            services.AddSingleton<App.Application.Features.Auth.IPasswords, App.Application.Features.Auth.Passwords>();
            services.AddSingleton<App.Application.Features.Auth.ITwoFactor, App.Application.Features.Auth.TwoFactor>();
            services.AddSingleton<App.Application.Features.Auth.Sessions>();
            services.AddScoped<App.Application.Features.Auth.IAuthService, App.Application.Features.Auth.AuthService>();
            services.AddScoped<App.Application.Features.Auth.ISignInAdmin, App.Application.Features.Auth.SignInAdminService>();
            services.AddScoped<IFilesService,FilesService>();
            services.AddScoped<App.Application.Features.Profiles.IProfileService, App.Application.Features.Profiles.ProfileService>();
            services.AddScoped<IFileGate,FileGate>();
            services.AddScoped<IFileCheck,FileCheck>();
            // Report downloads: one exporter per file format (a new format = a new class here).
            services.AddSingleton<IReportExporter,CsvReportExporter>();
            services.AddScoped<IReportExportService,ReportExportService>();
            // The engine, and around it the news of the tasks it opens and closes (TellingEngine).
            services.AddScoped<WorkflowEngine>();
            services.AddScoped<IWorkflowEngine, TellingEngine>();
            services.AddScoped<App.Application.Features.Engine.ITaskNews, App.Application.Features.Engine.TaskNews>();
            services.AddScoped<App.Application.Features.Assignments.ITaskPeople, App.Application.Features.Assignments.TaskPeople>();
            // Push notifications: which phones count, a person's phones, the app's badge (the sending is WebApp.API's).
            services.AddScoped<App.Application.Features.Push.IPushTargets, App.Application.Features.Push.PushTargets>();
            services.AddScoped<App.Application.Features.Push.IDevicesService, App.Application.Features.Push.DevicesService>();
            services.AddScoped<App.Application.Features.Push.IAppBadgeService, App.Application.Features.Push.AppBadgeService>();
            services.AddScoped<App.Application.Features.Push.IPushTextService, App.Application.Features.Push.PushTextService>();
            services.AddSingleton<App.Application.Features.Info.IInfoService, App.Application.Features.Info.InfoService>();
            services.AddScoped<IProcessStartService,ProcessStartService>();
            services.AddScoped<ITaskService,TaskService>();
            services.AddScoped<IDesignerService,DesignerService>();
            services.AddScoped<IPageDesignerService,PageDesignerService>();
            services.AddScoped<IRecordProcessService,RecordProcessService>();
            services.AddScoped<App.Application.Features.Settings.ICompanySettingsService,App.Application.Features.Settings.CompanySettingsService>();
            services.AddSingleton<App.Application.Features.Settings.CompanyLanguageCache>();
            services.AddScoped<IPageRules,PageRules>();
            // Without a development file writer (WebApp.API, Development only) the designer cannot write code.
            services.AddSingleton<IProcessCodeWriter,NoProcessCode>();
            services.AddSingleton<IProcessCodeState,NoPendingCode>();
            // What the last making of the process tables could not do as the code asks (the page designer shows it per table).
            services.AddSingleton<App.Application.Features.Processes.IProcessDataWarnings, App.Application.Features.Processes.ProcessDataWarnings>();
            services.AddScoped<IProcessCodeStateService,ProcessCodeStateService>();
            services.AddSingleton<ICodeEditors,NoCodeEditors>();
            services.AddScoped<IDashboardService,DashboardService>();
            services.AddScoped<App.Application.Features.Assistant.IAssistantService, App.Application.Features.Assistant.AssistantService>();
            services.AddScoped<App.Application.Features.Assistant.IAssistantMachineService, App.Application.Features.Assistant.AssistantMachineService>();
            // The business calendar: its page, and the company's working time every count asks (2026-11-15).
            services.AddScoped<App.Application.Features.Calendar.IBusinessCalendarService, App.Application.Features.Calendar.BusinessCalendarService>();
            services.AddScoped<App.Application.Features.Calendar.IWorkingTimes, App.Application.Features.Calendar.WorkingTimes>();
            services.AddScoped<App.Application.Features.Notifications.IInboxService, App.Application.Features.Notifications.InboxService>();
            services.AddScoped<IInstanceFlowService,InstanceFlowService>();
            services.AddScoped<App.Application.Features.InstanceFlow.IProcessFamily, App.Application.Features.InstanceFlow.ProcessFamily>();
            services.AddScoped<IOrganizationService,OrganizationService>();
            services.AddScoped<IDelegationsService,DelegationsService>();
            services.AddScoped<IProcessMonitorService,ProcessMonitorService>();
            services.AddFluentValidationAutoValidation();
            services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

            return services;
        }

        /// <summary>
        /// Registers the process code (App.Processes). Called by the composition root (WebApp.API), which is
        /// the only project that references that assembly; Application sees it only through App.Sdk.
        /// </summary>
        public static IServiceCollection AddProcesses(this IServiceCollection services, Assembly processCode)
        {
            services.AddSingleton(new ProcessCodeAssembly(processCode));
            services.AddSingleton<IProcessCatalog, ProcessCatalog>();
            return services;
        }
    }
}