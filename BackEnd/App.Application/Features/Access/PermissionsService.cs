using App.Application.Contracts.Persistence;
using App.Application.Features.Assignments;
using App.Application.Features.Engine;
using App.Application.Features.Projects;
using App.Application.Texts;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.Access
{
    // ---- What the Permissions screen gets ------------------------------------------------------

    /// <summary>A rule as the lists show it: how many are allowed and left out (nobody else has it).</summary>
    public record RuleSummaryDto
    {
        public string Code { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        /// <summary>The process (null: a page, administration or a project).</summary>
        public Guid? ProcessId { get; set; }
        /// <summary>The project (null: not a project's).</summary>
        public Guid? ProjectId { get; set; }
        /// <summary>The process or project has its own rule (false: it follows the general rule shown). Always true for a general rule.</summary>
        public bool OwnRule { get; set; }
        public int Allowed { get; set; }
        public int Denied { get; set; }
    }

    public record ProcessRulesDto
    {
        public Guid ProcessId { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<RuleSummaryDto> Rules { get; set; } = new();
        /// <summary>Who may start it: its start step's list in the design (read here, changed in the designer).</summary>
        public ProcessStartDto Start { get; set; } = new();
    }

    /// <summary>A project of the work tracker with its three rules: who sees it, works in it, administers it.</summary>
    public record ProjectRulesDto
    {
        public Guid ProjectId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>The lead administers it without being named.</summary>
        public string LeadName { get; set; } = string.Empty;
        public List<RuleSummaryDto> Rules { get; set; } = new();
    }

    /// <summary>A process's start step and its list ("Everyone", "- Ayse Kaya"): who may start the process.</summary>
    public record ProcessStartDto
    {
        /// <summary>The start step (the designer opens with it chosen); null: the design has none.</summary>
        public Guid? StepId { get; set; }
        public List<StartTargetDto> Targets { get; set; } = new();
    }

    public record StartTargetDto
    {
        public string Label { get; set; } = string.Empty;
        /// <summary>The target's people are left out.</summary>
        public bool IsExcluded { get; set; }
    }

    /// <summary>Someone a rule can name: everyone, a department (alone or with its sub-departments), a position or a person.</summary>
    public record PermissionTargetDto
    {
        /// <summary>Everyone, Department, DepartmentTree, Position or User.</summary>
        public string Level { get; set; } = string.Empty;
        /// <summary>The record (Guid.Empty for Everyone).</summary>
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Detail { get; set; }
    }

    public record PermissionsDto
    {
        /// <summary>The caller administers the product: they see and change everything. Otherwise only the projects they administer.</summary>
        public bool IsAdmin { get; set; }
        /// <summary>The general rules of what one may do with a process (a process follows them unless it has its own).</summary>
        public List<RuleSummaryDto> ProcessDefaults { get; set; } = new();
        public List<ProcessRulesDto> Processes { get; set; } = new();
        /// <summary>The general rules of the projects (a project follows them unless it has its own).</summary>
        public List<RuleSummaryDto> ProjectDefaults { get; set; } = new();
        public List<ProjectRulesDto> Projects { get; set; } = new();
        public List<PermissionTargetDto> Targets { get; set; } = new();
    }

    public record RuleExceptionDto
    {
        public string Level { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Detail { get; set; }
        public bool Allow { get; set; }
    }

    /// <summary>One rule: the ones named, allowed or left out (left out always wins); nobody else.</summary>
    public record RuleDto
    {
        public string Code { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        /// <summary>What it allows, in one sentence.</summary>
        public string Description { get; set; } = string.Empty;
        public Guid? ProcessId { get; set; }
        public string? ProcessName { get; set; }
        public Guid? ProjectId { get; set; }
        public string? ProjectName { get; set; }
        /// <summary>The process or project has its own rule; false: what is shown is the general rule it follows (read-only here).</summary>
        public bool OwnRule { get; set; }
        public List<RuleExceptionDto> Exceptions { get; set; } = new();
        public bool CanChange { get; set; }
    }

    /// <summary>One answer of "Check a person" for a project: may they see / work in / administer it, and why.</summary>
    public record PermissionVerdictDto
    {
        public string Code { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public bool Allowed { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    /// <summary>
    /// "Check a person": may they edit it (Allowed, and why), and may they start it (null: no process). For a project,
    /// Verdicts answers its three questions together.
    /// </summary>
    public record PermissionCheckDto
    {
        public bool Allowed { get; set; }
        public string Reason { get; set; } = string.Empty;
        /// <summary>In the process's start step list (null for the default editors: no process).</summary>
        public bool? CanStart { get; set; }
        public List<PermissionVerdictDto> Verdicts { get; set; } = new();
    }

    /// <summary>A rule: its code and its scope - a process, a project, or neither (the general rule).</summary>
    public record RuleKey(string Code, Guid? ProcessId, Guid? ProjectId = null);
    /// <summary>Names someone in a rule (Allow false: leaves them out). Id is unused for Everyone.</summary>
    public record SetRuleExceptionRequest(string Code, Guid? ProcessId, string Level, Guid Id, bool Allow, Guid? ProjectId = null);

    public interface IPermissionsService
    {
        Task<ServiceResult<PermissionsDto>> GetAsync();
        Task<ServiceResult<RuleDto>> GetRuleAsync(RuleKey key);
        Task<ServiceResult<RuleDto>> SetExceptionAsync(SetRuleExceptionRequest request);
        Task<ServiceResult<RuleDto>> RemoveExceptionAsync(RuleKey key, string level, Guid id);
        Task<ServiceResult<RuleDto>> GiveOwnRuleAsync(RuleKey key);
        Task<ServiceResult<RuleDto>> UseGeneralRuleAsync(RuleKey key);
        Task<ServiceResult<PermissionCheckDto>> CheckAsync(Guid userId, RuleKey key);
    }

    /// <summary>
    /// The Permissions screen. Who may use it (user decision 2026-10-30): an administrator everything; someone who
    /// administers a project (its lead, or by a rule) only that project's three rules - the processes, the general
    /// rules and the administrator rule are not theirs. Every change is one row of the rule's assignment (user
    /// decision 2026-10-07: Allow = an included row, Deny = a left-out one) and is saved through the administrator
    /// guard; the administrator rule is not changed here. A row names everyone, a department (alone, or with its
    /// sub-departments), a position or a person. The answer itself is always Grants' (PermissionResolver) and, for a
    /// project, ProjectAccess's (its chain and its lead): this service only writes what it reads. Rules are read with
    /// GetRulesAsync (tracked): the permission filter has loaded them already, and one row must be one object.
    /// </summary>
    public class PermissionsService(
        IUserRepository userRepository,
        IPositionRepository positionRepository,
        IDepartmentRepository departmentRepository,
        ITemplateWorkflowRepository templateRepository,
        IPermissionRepository permissionRepository,
        IGenericRepository<Assignment> assignmentRepository,
        IGenericRepository<Project> projectRepository,
        IPermissionResolver permissionResolver,
        IAssigneeResolver assigneeResolver,
        IStartAccess startAccess,
        IProjectAccess projectAccess,
        IAdminGuard adminGuard) : IPermissionsService
    {
        private const string LevelEveryone = "Everyone";
        private const string LevelUser = "User";
        private const string LevelPosition = "Position";
        private const string LevelDepartment = "Department";
        private const string LevelDepartmentTree = "DepartmentTree";
        private static string NotYours => Text.Of("permissions.notYours");

        public async Task<ServiceResult<PermissionsDto>> GetAsync()
        {
            var caller = await CallerAsync();
            if (caller is null)
                return ServiceResult<PermissionsDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            var (user, grants, isAdmin) = caller.Value;
            var administered = await projectAccess.AdministeredByAsync(grants, user);
            if (!isAdmin && administered.Count == 0)
                return ServiceResult<PermissionsDto>.Fail(Text.Of("permissions.cannotOpen"), HttpStatusCode.Forbidden);

            var rules = await permissionRepository.GetRulesAsync();
            var (users, positions, departments) = (await userRepository.GetAllAsync(), await positionRepository.GetAllAsync(), await departmentRepository.GetAllAsync());
            RuleSummaryDto Summary(PermissionInfo info, Permission? rule, Guid? processId, Guid? projectId, bool own) => new()
            {
                Code = info.Code,
                Label = info.Label,
                ProcessId = processId,
                ProjectId = projectId,
                OwnRule = own,
                Allowed = rule?.Assignees.Count(a => !a.Isexcluded) ?? 0,
                Denied = rule?.Assignees.Count(a => a.Isexcluded) ?? 0
            };
            Permission? General(string code) => rules.FirstOrDefault(r => r.Code == code && Grants.IsGeneral(r));
            var processCodes = PermissionCatalog.All.Where(p => p.Scope == PermissionScope.Process).ToList();
            var projectCodes = PermissionCatalog.All.Where(p => p.Scope == PermissionScope.Project).ToList();

            var processes = new List<ProcessRulesDto>();
            if (isAdmin)
            {
                var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);
                foreach (var t in (await templateRepository.GetAllAsync()).Where(t => !t.Isdeleted).OrderBy(t => t.Name))
                {
                    // Who may start it is its start step's list (live design), shown here as the designer has it.
                    var start = (await templateRepository.GetDesignAsync(t.Id))?.TemplateWorkflowSteps.FirstOrDefault(s => s.Steptype == WorkflowStepTypes.Start);
                    processes.Add(new ProcessRulesDto
                    {
                        ProcessId = t.Id,
                        Name = t.Name,
                        Rules = processCodes.Select(p =>
                        {
                            var own = rules.FirstOrDefault(r => r.Code == p.Code && r.Templateworkflowid == t.Id);
                            return Summary(p, own ?? General(p.Code), t.Id, null, own is not null);
                        }).ToList(),
                        Start = new ProcessStartDto
                        {
                            StepId = start?.Id,
                            Targets = (start?.Assignees ?? []).OrderBy(a => a.Isexcluded).ThenBy(a => a.Createdat)
                                .Select(a => new StartTargetDto { Label = assignees.LabelOf(a.Assigneetype, a.Userid, a.Positionid, a.Departmentid), IsExcluded = a.Isexcluded }).ToList()
                        }
                    });
                }
            }

            var people = users.ToDictionary(u => u.Id);
            var projects = (isAdmin ? (await projectRepository.GetAllAsync()).Where(p => !p.Isdeleted).OrderBy(p => p.Name).ToList() : administered)
                .Select(p => new ProjectRulesDto
                {
                    ProjectId = p.Id,
                    Code = p.Code,
                    Name = p.Name,
                    LeadName = people.TryGetValue(p.Leaduserid, out var lead) ? $"{lead.Firstname} {lead.Lastname}" : string.Empty,
                    Rules = projectCodes.Select(c =>
                    {
                        var own = rules.FirstOrDefault(r => r.Code == c.Code && r.Projectid == p.Id);
                        return Summary(c, own ?? General(c.Code), null, p.Id, own is not null);
                    }).ToList()
                }).ToList();

            return ServiceResult<PermissionsDto>.Success(new PermissionsDto
            {
                IsAdmin = isAdmin,
                ProcessDefaults = isAdmin ? processCodes.Select(p => Summary(p, General(p.Code), null, null, true)).ToList() : [],
                Processes = processes,
                ProjectDefaults = isAdmin ? projectCodes.Select(p => Summary(p, General(p.Code), null, null, true)).ToList() : [],
                Projects = projects,
                Targets = Targets(users, positions, departments)
            });
        }

        public async Task<ServiceResult<RuleDto>> GetRuleAsync(RuleKey key)
        {
            if (await ProblemAsync(key) is { } problem)
                return Fail(problem.Message, problem.Status);
            return ServiceResult<RuleDto>.Success(await BuildAsync(key));
        }

        public async Task<ServiceResult<RuleDto>> SetExceptionAsync(SetRuleExceptionRequest request)
        {
            var key = new RuleKey(request.Code, request.ProcessId, request.ProjectId);
            if (await ProblemAsync(key) is { } gate)
                return Fail(gate.Message, gate.Status);
            var (rule, problem) = await ChangeableAsync(key);
            if (problem is not null)
                return Fail(problem);
            var target = request.Level switch
            {
                LevelEveryone => new Assignee(),
                LevelUser => await userRepository.GetByIdAsync(request.Id) is { Isdeleted: false } ? new Assignee { Userid = request.Id } : null,
                LevelPosition => await positionRepository.GetByIdAsync(request.Id) is { Isdeleted: false } ? new Assignee { Positionid = request.Id } : null,
                LevelDepartment or LevelDepartmentTree => await departmentRepository.GetByIdAsync(request.Id) is { Isdeleted: false } ? new Assignee { Departmentid = request.Id } : null,
                _ => null
            };
            if (target is null)
                return Fail(request.Level switch
                {
                    LevelUser => Text.Of("permissions.choosePerson"),
                    LevelPosition => Text.Of("permissions.choosePosition"),
                    LevelDepartment or LevelDepartmentTree => Text.Of("permissions.chooseDepartment"),
                    _ => Text.Of("permissions.chooseTarget")
                });
            rule!.Assignment ??= new Assignment { Createdat = DateTime.UtcNow };
            if (RowOf(rule, request.Level, request.Id) is { } row)
                row.Isexcluded = !request.Allow;
            else
            {
                target.Assigneetype = request.Level;
                target.Isexcluded = !request.Allow;
                target.Createdat = DateTime.UtcNow;
                rule.Assignment.Assignees.Add(target);
            }
            return await SaveAsync(key);
        }

        public async Task<ServiceResult<RuleDto>> RemoveExceptionAsync(RuleKey key, string level, Guid id)
        {
            if (await ProblemAsync(key) is { } gate)
                return Fail(gate.Message, gate.Status);
            var (rule, problem) = await ChangeableAsync(key);
            if (problem is not null)
                return Fail(problem);
            if (RowOf(rule!, level, id) is not { } row)
                return Fail(Text.Of("permissions.exceptionNotInRule"), HttpStatusCode.NotFound);
            rule!.Assignment!.Assignees.Remove(row);
            // An empty list is no list (as a step's): the rule names nobody.
            if (rule.Assignment.Assignees.Count == 0)
            {
                assignmentRepository.Delete(rule.Assignment);
                rule.Assignment = null;
            }
            return await SaveAsync(key);
        }

        // A process's or project's own rule starts as a copy of the general rule it followed: nothing changes until edited.
        public async Task<ServiceResult<RuleDto>> GiveOwnRuleAsync(RuleKey key)
        {
            if (await ProblemAsync(key) is { } problem)
                return Fail(problem.Message, problem.Status);
            if (key.ProcessId is null && key.ProjectId is null)
                return Fail(Text.Of("permissions.ownRuleOnly"));
            if (key.Code == PermissionCodes.Admin)
                return Fail(AdminIsAPosition);
            var rules = await permissionRepository.GetRulesAsync();
            if (rules.Any(p => Own(p, key)))
                return ServiceResult<RuleDto>.Success(await BuildAsync(key));
            var general = rules.First(p => p.Code == key.Code && Grants.IsGeneral(p));
            var now = DateTime.UtcNow;
            await permissionRepository.AddAsync(new Permission
            {
                Id = Guid.NewGuid(),
                Code = key.Code,
                Templateworkflowid = key.ProcessId,
                Projectid = key.ProjectId,
                Assignment = general.Assignees.Count == 0 ? null : new Assignment
                {
                    Createdat = now,
                    Assignees = general.Assignees.Select(a => new Assignee
                    {
                        Assigneetype = a.Assigneetype, Userid = a.Userid, Positionid = a.Positionid, Departmentid = a.Departmentid,
                        Isexcluded = a.Isexcluded, Createdat = now
                    }).ToList()
                }
            });
            return await SaveAsync(key);
        }

        // Back to the general rule: the process's or project's own rule and its list go.
        public async Task<ServiceResult<RuleDto>> UseGeneralRuleAsync(RuleKey key)
        {
            if (await ProblemAsync(key) is { } problem)
                return Fail(problem.Message, problem.Status);
            if (key.ProcessId is null && key.ProjectId is null)
                return Fail(Text.Of("permissions.defaultRuleOnly"));
            if ((await permissionRepository.GetRulesAsync()).FirstOrDefault(p => Own(p, key)) is { } own)
            {
                permissionRepository.Delete(own);
                if (own.Assignment is { } list)
                    assignmentRepository.Delete(list);
            }
            return await SaveAsync(key);
        }

        public async Task<ServiceResult<PermissionCheckDto>> CheckAsync(Guid userId, RuleKey key)
        {
            if (await ProblemAsync(key) is { } problem)
                return ServiceResult<PermissionCheckDto>.Fail(problem.Message, problem.Status);
            if (await userRepository.GetByIdAsync(userId) is not { } user)
                return ServiceResult<PermissionCheckDto>.Fail(Text.Of("common.personNotFound"), HttpStatusCode.NotFound);
            var grants = await permissionResolver.LoadAsync();
            var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);

            if (key.ProjectId is Guid projectId)
            {
                if (await projectRepository.GetByIdAsync(projectId) is not { Isdeleted: false } project)
                    return ServiceResult<PermissionCheckDto>.Fail(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound);
                var rights = projectAccess.RightsOf(grants, user, project);
                var codes = PermissionCatalog.All.Where(p => p.Scope == PermissionScope.Project).ToList();
                // Each covers the ones before it: a higher code that allows explains a lower one.
                string ReasonOf(int index)
                {
                    if (user.Isdeleted)
                        return Text.Of("permissions.personDeleted");
                    if (project.Leaduserid == user.Id)
                        return Text.Of("permissions.leadAdministers");
                    for (var i = codes.Count - 1; i > index; i--)
                        if (grants.HasInProject(user, codes[i].Code, projectId))
                            return Text.Of("permissions.includedBy", new { permission = codes[i].Label, reason = Reason(grants.ExplainInProject(user, codes[i].Code, projectId), assignees, project.Id) });
                    return Reason(grants.ExplainInProject(user, codes[index].Code, projectId), assignees, project.Id);
                }
                bool[] allowed = [rights.CanBrowse, rights.CanWork, rights.CanAdmin];
                return ServiceResult<PermissionCheckDto>.Success(new PermissionCheckDto
                {
                    Allowed = rights.CanAdmin,
                    Reason = ReasonOf(codes.Count - 1),
                    Verdicts = codes.Select((c, i) => new PermissionVerdictDto { Code = c.Code, Label = c.Label, Allowed = allowed[i], Reason = ReasonOf(i) }).ToList()
                });
            }

            var decision = grants.Explain(user, key.Code, key.ProcessId);
            return ServiceResult<PermissionCheckDto>.Success(new PermissionCheckDto
            {
                Allowed = decision.Allowed,
                Reason = Reason(decision, assignees, null, key.ProcessId),
                CanStart = key.ProcessId is Guid processId ? await startAccess.CanStartAsync(processId, userId) : null
            });
        }

        // Why: the row that decided, as lists name it ("Allowed by Department: Sales and its sub-departments.").
        private static string Reason(PermissionDecision decision, Assignees assignees, Guid? projectId, Guid? processId = null)
        {
            var whose = decision.Rule is { } rule && Grants.IsGeneral(rule) && (projectId is not null || processId is not null)
                ? " " + (projectId is not null ? Text.Of("permissions.defaultProjectAccess") : Text.Of("permissions.defaultDesignAccess"))
                : "";
            return decision.Source switch
            {
                PermissionSource.Administrator => Text.Of("permissions.adminHasAll"),
                PermissionSource.Default => Text.Of("permissions.nobodyNamesThem", new { whose }),
                PermissionSource.Inactive => Text.Of("permissions.personDeleted"),
                PermissionSource.NoRule => Text.Of("permissions.noRule"),
                _ => decision.Allowed
                    ? Text.Of("permissions.allowedBy", new { who = assignees.LabelOf(decision.Row!.Assigneetype, decision.Row.Userid, decision.Row.Positionid, decision.Row.Departmentid), whose })
                    : Text.Of("permissions.deniedBy", new { who = assignees.LabelOf(decision.Row!.Assigneetype, decision.Row.Userid, decision.Row.Positionid, decision.Row.Departmentid), whose })
            };
        }

        // ---- Rules ---------------------------------------------------------------------------

        // The caller, the rules and whether they administer the product (null: nobody signed in).
        private async Task<(User User, Grants Grants, bool IsAdmin)?> CallerAsync()
        {
            if (await projectAccess.CallerAsync() is not { } user)
                return null;
            var grants = await permissionResolver.LoadAsync();
            return (user, grants, grants.Has(user, PermissionCodes.Admin));
        }

        // Whether the caller may read and change the rule, and whether the rule is a known one in its scope.
        private async Task<TicketProblem?> ProblemAsync(RuleKey key)
        {
            if (Validate(key) is string invalid)
                return new(invalid);
            var caller = await CallerAsync();
            if (caller is null)
                return new(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            var (user, grants, isAdmin) = caller.Value;
            if (isAdmin)
                return null;
            if (key.ProjectId is Guid projectId && await projectRepository.GetByIdAsync(projectId) is { Isdeleted: false } project
                && projectAccess.RightsOf(grants, user, project).CanAdmin)
                return null;
            return new(NotYours, HttpStatusCode.Forbidden);
        }

        private static string? Validate(RuleKey key) => PermissionCatalog.Of(key.Code) switch
        {
            null => Text.Of("permissions.unknown"),
            _ when key.ProcessId is not null && key.ProjectId is not null => Text.Of("permissions.processOrProject"),
            { Scope: not PermissionScope.Process } when key.ProcessId is not null => Text.Of("permissions.notPerProcess"),
            { Scope: not PermissionScope.Project } when key.ProjectId is not null => Text.Of("permissions.notPerProject"),
            _ => null
        };

        // The process's or project's own rule.
        private static bool Own(Permission rule, RuleKey key) =>
            rule.Code == key.Code && rule.Templateworkflowid == key.ProcessId && rule.Projectid == key.ProjectId;

        // The rule a change edits: a page's, the general rule, or the process's / project's own (one following the
        // general rule must get its own first).
        private async Task<(Permission? Rule, string? Problem)> ChangeableAsync(RuleKey key)
        {
            if (key.Code == PermissionCodes.Admin)
                return (null, AdminIsAPosition);
            var rule = (await permissionRepository.GetRulesAsync()).FirstOrDefault(p => Own(p, key));
            if (rule is null)
                return (null, key.ProjectId is not null ? Text.Of("permissions.projectUsesDefault")
                    : key.ProcessId is not null ? Text.Of("permissions.processUsesDefault")
                    : Text.Of("permissions.noRuleInDatabase"));
            return (rule, null);
        }

        // A rule's row for everyone, a person, a position or a department (alone or with its sub-departments).
        private static Assignee? RowOf(Permission rule, string level, Guid id) => rule.Assignees.FirstOrDefault(a => a.Assigneetype == level && level switch
        {
            LevelEveryone => true,
            LevelUser => a.Userid == id,
            LevelPosition => a.Positionid == id,
            LevelDepartment or LevelDepartmentTree => a.Departmentid == id,
            _ => false
        });

        // Administrators are whoever sits in the Administrator position (user decision 2026-10-04): not edited here.
        private static string AdminIsAPosition => Text.Of("permissions.adminIsAPosition");

        private async Task<ServiceResult<RuleDto>> SaveAsync(RuleKey key)
        {
            if (await adminGuard.SaveAsync() is string problem)
                return Fail(problem);
            return ServiceResult<RuleDto>.Success(await BuildAsync(key));
        }

        private async Task<RuleDto> BuildAsync(RuleKey key)
        {
            var info = PermissionCatalog.Of(key.Code)!;
            var rules = await permissionRepository.GetRulesAsync();
            var own = key.ProcessId is not null || key.ProjectId is not null ? rules.FirstOrDefault(r => Own(r, key)) : null;
            var rule = own ?? rules.FirstOrDefault(r => r.Code == key.Code && Grants.IsGeneral(r));
            var users = (await userRepository.GetAllAsync()).ToDictionary(u => u.Id);
            var positions = (await positionRepository.GetAllAsync()).ToDictionary(x => x.Id);
            var departments = (await departmentRepository.GetAllAsync()).ToDictionary(x => x.Id);
            string? DepartmentOf(Guid? positionId) =>
                positionId is Guid x && positions.TryGetValue(x, out var pos) && pos.Departmentid is Guid d && departments.TryGetValue(d, out var dep) ? dep.Name : null;
            string DepartmentName(Guid id) => departments.TryGetValue(id, out var d) ? d.Name : Text.Of("permissions.deletedDepartment");
            // Everyone, departments, then positions, then people (the screen's order).
            var exceptions = (rule?.Assignees ?? [])
                .OrderBy(a => a.Assigneetype switch { LevelEveryone => 0, LevelDepartmentTree => 1, LevelDepartment => 2, LevelPosition => 3, _ => 4 }).ThenBy(a => a.Createdat)
                .Select(a => a.Assigneetype switch
                {
                    LevelEveryone => new RuleExceptionDto { Level = LevelEveryone, Id = Guid.Empty, Allow = !a.Isexcluded, Name = Text.Of("permissions.everyone") },
                    LevelDepartmentTree => new RuleExceptionDto
                    {
                        Level = LevelDepartmentTree, Id = a.Departmentid!.Value, Allow = !a.Isexcluded,
                        Name = DepartmentName(a.Departmentid.Value), Detail = Text.Of("permissions.andSubDepartments")
                    },
                    LevelDepartment => new RuleExceptionDto
                    {
                        Level = LevelDepartment, Id = a.Departmentid!.Value, Allow = !a.Isexcluded, Name = DepartmentName(a.Departmentid.Value)
                    },
                    LevelPosition => new RuleExceptionDto
                    {
                        Level = LevelPosition, Id = a.Positionid!.Value, Allow = !a.Isexcluded,
                        Name = positions.TryGetValue(a.Positionid.Value, out var x) ? x.Name : Text.Of("permissions.deletedPosition"),
                        Detail = DepartmentOf(a.Positionid)
                    },
                    _ => new RuleExceptionDto
                    {
                        Level = LevelUser, Id = a.Userid!.Value, Allow = !a.Isexcluded,
                        Name = users.TryGetValue(a.Userid.Value, out var u) ? $"{u.Firstname} {u.Lastname}" : Text.Of("permissions.deletedPerson"),
                        Detail = users.TryGetValue(a.Userid.Value, out var uu) && uu.Positionid is Guid pos && positions.TryGetValue(pos, out var pp) ? pp.Name : null
                    }
                }).ToList();
            return new RuleDto
            {
                Code = key.Code,
                Label = info.Label,
                Description = info.Description,
                ProcessId = key.ProcessId,
                ProcessName = key.ProcessId is Guid id ? (await templateRepository.GetByIdAsync(id))?.Name : null,
                ProjectId = key.ProjectId,
                ProjectName = key.ProjectId is Guid projectId ? (await projectRepository.GetByIdAsync(projectId))?.Name : null,
                OwnRule = (key.ProcessId is null && key.ProjectId is null) || own is not null,
                Exceptions = exceptions,
                CanChange = key.Code != PermissionCodes.Admin
            };
        }

        // Who a rule can name: everyone first, then departments (with their sub-departments where they have some),
        // positions, people.
        private static List<PermissionTargetDto> Targets(List<User> users, List<Position> positions, List<Department> departments)
        {
            var departmentNames = departments.ToDictionary(d => d.Id, d => d.Name);
            var positionsById = positions.ToDictionary(p => p.Id);
            var active = departments.Where(d => !d.Isdeleted).OrderBy(d => d.Name).ToList();
            return new[] { new PermissionTargetDto { Level = LevelEveryone, Id = Guid.Empty, Name = Text.Of("permissions.everyone"), Detail = Text.Of("permissions.everyoneInCompany") } }
                .Concat(active.Select(d => new PermissionTargetDto { Level = LevelDepartment, Id = d.Id, Name = d.Name }))
                .Concat(active.Where(d => active.Any(c => c.Parentdepartmentid == d.Id))
                    .Select(d => new PermissionTargetDto { Level = LevelDepartmentTree, Id = d.Id, Name = d.Name, Detail = Text.Of("permissions.andSubDepartments") }))
                .Concat(positions.Where(p => !p.Isdeleted).OrderBy(p => p.Name)
                    .Select(p => new PermissionTargetDto { Level = LevelPosition, Id = p.Id, Name = p.Name,
                        Detail = p.Departmentid is Guid d ? departmentNames.GetValueOrDefault(d) : null }))
                .Concat(users.Where(u => !u.Isdeleted).OrderBy(u => u.Firstname).ThenBy(u => u.Lastname)
                    .Select(u => new PermissionTargetDto { Level = LevelUser, Id = u.Id, Name = $"{u.Firstname} {u.Lastname}",
                        Detail = u.Positionid is Guid p && positionsById.TryGetValue(p, out var pos) ? pos.Name : null }))
                .ToList();
        }

        private static ServiceResult<RuleDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<RuleDto>.Fail(message, status);
    }
}
