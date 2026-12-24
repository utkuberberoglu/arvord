using App.Application.Contracts.Persistence;
using App.Persistence.Engines;
using App.Persistence.Repositories.Delegations;
using App.Persistence.Repositories.Departments;
using App.Persistence.Repositories.Assignments;
using App.Persistence.Repositories.Permissions;
using App.Persistence.Repositories.Positions;
using App.Persistence.Repositories.TemplateWorkflows;
using App.Persistence.Repositories.TemplateWorkflowStepActions;
using App.Persistence.Repositories.TemplateWorkflowSteps;
using App.Persistence.Repositories.TemplateWorkflowTransitions;
using App.Persistence.Repositories.Users;
using App.Persistence.Repositories.WorkflowInstances;
using App.Persistence.Repositories.WorkflowStepActions;
using App.Persistence.Repositories.WorkflowSteps;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using App.Persistence.Interceptors;
using App.Persistence.Audit;
using App.Application.Features.Access;
using App.Persistence.ProcessData;
using App.Application.Features.Processes;
using Microsoft.Extensions.DependencyInjection;

namespace App.Persistence.Extensions
{
    public static class RepositoryExtensions
    {
        public static IServiceCollection AddRepositories(this IServiceCollection services, IConfiguration configuration)
        {
            // The database: Database:Engine names the product (none: SqlServer, so settings from before it existed keep
            // working) and ConnectionStrings:Database reaches it (its older name ConnectionStrings:SqlServer is read too).
            var engine = DatabaseEngine.For(configuration["Database:Engine"]);
            var connection = configuration.GetConnectionString("Database") ?? configuration.GetConnectionString("SqlServer")
                ?? throw new InvalidOperationException("ConnectionStrings:Database is missing from appsettings.json.");
            services.AddSingleton(engine);

            // AppDbContext is the engine's subclass (its migrations are that database's). The audit log is written by the save
            // itself, for the person of the request (ICurrentUser).
            engine.AddContext(services, connection, (provider, options) =>
                // The rows' own times first (CreatedAt, UpdatedAt), then the audit record of the same save; last, what the save
                // changed for the read caches (the organization, the running work).
                options.AddInterceptors(new TimestampInterceptor(), new AuditDbContextInterceptor(provider.GetRequiredService<ICurrentUser>()),
                    new DataChangeInterceptor(provider.GetRequiredService<App.Application.Features.Caching.IDataChanges>())));

            services.AddScoped<IDelegationRepository, DelegationRepository>();
            services.AddScoped<IDepartmentRepository, DepartmentRepository>();
            services.AddScoped<IPermissionRepository, PermissionRepository>();
            services.AddScoped<IAssignmentRepository, AssignmentRepository>();
            services.AddScoped<IAuditLogStore, AuditLogStore>();
            services.AddScoped<IPositionRepository, PositionRepository>();
            services.AddScoped<ITemplateWorkflowRepository, TemplateWorkflowRepository>();
            services.AddScoped<ITemplateWorkflowStepActionRepository, TemplateWorkflowStepActionRepository>();
            services.AddScoped<ITemplateWorkflowStepRepository, TemplateWorkflowStepRepository>();
            services.AddScoped<ITemplateWorkflowTransitionRepository, TemplateWorkflowTransitionRepository>();
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IWorkflowInstanceRepository, WorkflowInstanceRepository>();
            services.AddScoped<IWorkflowStepActionRepository, WorkflowStepActionRepository>();
            services.AddScoped<IWorkflowStepRepository, WorkflowStepRepository>();
            services.AddScoped<IProjectTicketRepository, App.Persistence.Repositories.Projects.ProjectTicketRepository>();
            services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<IAppLocks, AppLocks>();
            // Process code reads its models and the product tables through one EF context per request (SDK 1.17), with EF's
            // Include behind the SDK's.
            services.AddScoped<ProcessQueries>();
            services.AddScoped<IProcessDataStore, ProcessDataStore>();
            services.AddScoped<IProductTables, ProductTables>();
            ProcessDataContext.ConnectIncludes();
            engine.AddSearch(services);
            services.AddScoped<App.Application.Features.Chat.IChatRetention, App.Persistence.Chat.ChatRetentionStore>();
            services.AddScoped<App.Application.Features.Files.IFileCleanup, App.Persistence.Files.FileCleanup>();
            services.AddSingleton<App.Application.Features.Files.IFileFacts, App.Persistence.Files.FileFacts>();
            services.AddScoped<App.Application.Features.Auth.ISignInStore, App.Persistence.Auth.SignInStore>();
            services.AddScoped<App.Application.Features.Auth.IFirstAdministrator, App.Persistence.Auth.FirstAdministratorStore>();
            services.AddScoped<App.Application.Features.Installation.IInstallationFacts, App.Persistence.Installation.InstallationFacts>();

            return services;
        }
    }
}
