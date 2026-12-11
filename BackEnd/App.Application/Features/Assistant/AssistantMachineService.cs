using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Info;
using App.Application.Features.Realtime;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Net;

namespace App.Application.Features.Assistant
{
    public record AssistantGpuDto
    {
        public string Name { get; set; } = string.Empty;
        public double? MemoryGb { get; set; }
    }

    /// <summary>A model on the computer's disk.</summary>
    public record AssistantModelDto
    {
        public string Name { get; set; } = string.Empty;
        public double SizeGb { get; set; }
    }

    public record AssistantDownloadDto
    {
        public string Model { get; set; } = string.Empty;
        public long Completed { get; set; }
        public long Total { get; set; }
    }

    /// <summary>A suggested model and whether it runs on this computer (Fits) or is on its disk already (OnDisk).</summary>
    public record AssistantSuggestionDto
    {
        public string Name { get; set; } = string.Empty;
        public double SizeGb { get; set; }
        public double MemoryGb { get; set; }
        public string Note { get; set; } = string.Empty;
        public bool Fits { get; set; }
        public bool OnDisk { get; set; }
    }

    /// <summary>
    /// One of the assistant's computers. State (AssistantMachineService.StateOf, the one rule): Offline (not connected),
    /// Off (switched off), Failed (Problem says why), Downloading (Download), NoModel, Loading (the chosen model is being
    /// made ready), Ready. LastSeenAt: when it last went, while it is not connected (since the server started).
    /// </summary>
    public record AssistantMachineDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsOn { get; set; }
        public string? Model { get; set; }
        public string State { get; set; } = string.Empty;
        public bool Connected { get; set; }
        public DateTime? LastSeenAt { get; set; }
        public string? AppVersion { get; set; }
        public string? OllamaVersion { get; set; }
        public double? MemoryGb { get; set; }
        public List<AssistantGpuDto> Gpus { get; set; } = new();
        public double? DiskFreeGb { get; set; }
        public List<AssistantModelDto> Models { get; set; } = new();
        public AssistantDownloadDto? Download { get; set; }
        public double? TokensPerSecond { get; set; }
        public DateTime? MeasuredAt { get; set; }
        public string? Problem { get; set; }
        public List<AssistantSuggestionDto> Suggested { get; set; } = new();
    }

    /// <summary>Administration → Assistant: its name, whether it is on, its computers, the app's download address (null: not built).</summary>
    public record AssistantStatusDto
    {
        public string Name { get; set; } = string.Empty;
        public bool IsOn { get; set; }
        public List<AssistantMachineDto> Machines { get; set; } = new();
        public string? AppUrl { get; set; }
    }

    /// <summary>The line an administrator pastes into the app on the computer, and until when it works.</summary>
    public record AssistantCodeDto
    {
        public string Code { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
    }

    public record AssistantSwitchRequest
    {
        public bool IsOn { get; set; }
    }

    public record AssistantModelRequest
    {
        public string? Model { get; set; }
    }

    /// <summary>A paired computer's Id and its key (given this once).</summary>
    public sealed record AssistantPairing(Guid MachineId, string Key);

    public static class AssistantNews
    {
        /// <summary>{ }: an assistant's computer changed (paired, connected, went, downloading, ready); the administrators' page reads again.</summary>
        public const string Changed = "assistant.changed";
        /// <summary>
        /// { isOn }: the assistant went on or off (IsOn), to everyone online - the chat lists it, and its conversation takes
        /// messages or shows why not (user decision 2026-12-04).
        /// </summary>
        public const string Switched = "assistant.switched";
    }

    public interface IAssistantMachineService
    {
        /// <summary>The assistant is on: a computer for it is switched on (whether it is connected is the answer's matter).</summary>
        bool IsOn();

        Task<ServiceResult<AssistantStatusDto>> GetAsync();
        Task<ServiceResult<AssistantCodeDto>> CodeAsync();
        Task<ServiceResult<AssistantStatusDto>> SwitchAsync(Guid machineId, bool isOn);
        Task<ServiceResult<AssistantStatusDto>> ChooseModelAsync(Guid machineId, string? model);
        Task<ServiceResult<AssistantStatusDto>> RemoveModelAsync(Guid machineId, string? model);
        Task<ServiceResult<AssistantStatusDto>> TestAsync(Guid machineId);
        Task<ServiceResult<AssistantStatusDto>> RemoveAsync(Guid machineId);

        /// <summary>The computer's own: its code becomes its row and its key; the problem in a sentence for the person at it.</summary>
        Task<(AssistantPairing? Pairing, string? Problem)> PairAsync(string? sealedPart, string? name);

        /// <summary>The computer's row, when the key is its.</summary>
        AssistantMachine? Verify(Guid machineId, string key);

        /// <summary>The computer's own: it leaves (its app was disconnected on it); false when the key is not its.</summary>
        Task<bool> LeaveAsync(Guid machineId, string key);

        /// <summary>Tells the administrators online that the page changed (AssistantNews.Changed).</summary>
        Task TellAdministratorsAsync();
    }

    /// <summary>
    /// The assistant's computers (user decision 2026-11-07): the one writer of AssistantMachines and the administrators'
    /// page (Administration → Assistant; the controller lets only administrators in). A computer pairs with a code made
    /// here, then connects out to the server (AssistantLink); what it is now comes from that connection, what an
    /// administrator chose (its model, the switch) is its row, and every change is told to it at once.
    /// </summary>
    public sealed class AssistantMachineService(
        IGenericRepository<AssistantMachine> machines,
        IGenericRepository<User> users,
        IUnitOfWork unitOfWork,
        IAssistantLink link,
        IAssistantCodes codes,
        IPermissionResolver permissionResolver,
        IPresence presence,
        IRealtime realtime,
        IOptions<AssistantOption> assistant,
        IOptions<ServerOption> server) : IAssistantMachineService
    {
        private static string NotFound => Text.Of("assistant.computerRemoved");

        public bool IsOn() => machines.Where(m => m.Ison).Any();

        public Task<ServiceResult<AssistantStatusDto>> GetAsync() => Task.FromResult(ServiceResult<AssistantStatusDto>.Success(Status()));

        public Task<ServiceResult<AssistantCodeDto>> CodeAsync()
        {
            var (address, problem) = ServerAddress.Check(server.Value.Address);
            if (problem is not null)
                return Task.FromResult(ServiceResult<AssistantCodeDto>.Fail(problem, HttpStatusCode.Conflict));
            var life = TimeSpan.FromMinutes(Math.Max(1, assistant.Value.PairingMinutes));
            return Task.FromResult(ServiceResult<AssistantCodeDto>.Success(new AssistantCodeDto
            {
                Code = codes.CodeOf(address!, Guid.NewGuid(), life),
                ExpiresAt = DateTime.UtcNow.Add(life)
            }));
        }

        public Task<ServiceResult<AssistantStatusDto>> SwitchAsync(Guid machineId, bool isOn) =>
            ChangeAsync(machineId, machine => machine.Ison = isOn);

        public Task<ServiceResult<AssistantStatusDto>> ChooseModelAsync(Guid machineId, string? model)
        {
            var name = model?.Trim();
            if (AssistantMachineRules.ModelProblem(name) is string problem)
                return Task.FromResult(Fail(problem));
            return ChangeAsync(machineId, machine => machine.Model = name);
        }

        public async Task<ServiceResult<AssistantStatusDto>> RemoveModelAsync(Guid machineId, string? model)
        {
            var name = model?.Trim() ?? string.Empty;
            if (AssistantMachineRules.ModelProblem(name) is string problem)
                return Fail(problem);
            if (machines.Where(m => m.Id == machineId).FirstOrDefault() is not { } machine)
                return Fail(NotFound, HttpStatusCode.NotFound);
            if (!link.StateOf(machineId).Connected)
                return Fail(Text.Of("assistant.notConnected"));
            // The one in use can go too (user decision 2026-11-07): it stops being the choice first - told to the computer
            // before the removal, so it unloads it - and the assistant has no model until another is chosen.
            if (AssistantMachineRules.SameModel(machine.Model, name))
            {
                machine.Model = null;
                machines.Update(machine);
                await unitOfWork.SaveChangesAsync();
                await link.ChangedAsync(machineId);
            }
            link.RemoveModel(machineId, name);
            await TellAdministratorsAsync();
            return ServiceResult<AssistantStatusDto>.Success(Status());
        }

        public async Task<ServiceResult<AssistantStatusDto>> TestAsync(Guid machineId)
        {
            if (machines.Where(m => m.Id == machineId).FirstOrDefault() is not { } machine)
                return Fail(NotFound, HttpStatusCode.NotFound);
            var live = link.StateOf(machineId);
            if (StateOf(machine, live) != MachineStates.Ready)
                return Fail(Text.Of("assistant.notReady"));
            var (_, problem) = await link.TestAsync(machineId, CancellationToken.None);
            if (problem is not null)
                return Fail(problem);
            await TellAdministratorsAsync();
            return ServiceResult<AssistantStatusDto>.Success(Status());
        }

        public async Task<ServiceResult<AssistantStatusDto>> RemoveAsync(Guid machineId)
        {
            if (machines.Where(m => m.Id == machineId).FirstOrDefault() is not { } machine)
                return Fail(NotFound, HttpStatusCode.NotFound);
            var wasOn = IsOn();
            machines.Delete(machine);
            await unitOfWork.SaveChangesAsync();
            link.Forget(machineId);
            await TellAsync(wasOn);
            return ServiceResult<AssistantStatusDto>.Success(Status());
        }

        public async Task<(AssistantPairing? Pairing, string? Problem)> PairAsync(string? sealedPart, string? name)
        {
            var again = Text.Of("assistant.getNewCode");
            if (codes.MachineOf(sealedPart) is not Guid machineId)
                return (null, Text.Of("assistant.codeBroken", new { again }));
            if (machines.Where(m => m.Id == machineId).Any())
                return (null, Text.Of("assistant.codeUsed", new { again }));
            var wasOn = IsOn();
            var computer = AssistantMachineRules.NameOf(name);
            // The same computer paired again (its app installed again): its earlier row goes, so the page shows it once - but
            // not one that is connected now, which is another computer of the same name.
            var earlier = machines.Where(m => m.Name == computer).ToList().Where(m => !link.StateOf(m.Id).Connected).ToList();
            foreach (var row in earlier)
                machines.Delete(row);
            var key = AssistantMachineRules.NewKey();
            await machines.AddAsync(new AssistantMachine
            {
                Id = machineId,
                Name = computer,
                Keyhash = AssistantMachineRules.HashOf(key),
                Ison = true // no model until an administrator chooses one, as for any new computer
            });
            try
            {
                await unitOfWork.SaveChangesAsync();
            }
            catch (Exception) when (machines.Where(m => m.Id == machineId).Any())
            {
                return (null, Text.Of("assistant.codeUsed", new { again })); // the same code twice at once: the key stops the second
            }
            foreach (var row in earlier)
                link.Forget(row.Id);
            await TellAsync(wasOn);
            return (new AssistantPairing(machineId, key), null);
        }

        public AssistantMachine? Verify(Guid machineId, string key) =>
            machines.Where(m => m.Id == machineId).FirstOrDefault() is { } machine && AssistantMachineRules.Matches(machine.Keyhash, key)
                ? machine
                : null;

        public async Task<bool> LeaveAsync(Guid machineId, string key)
        {
            if (Verify(machineId, key) is not { } machine)
                return false;
            var wasOn = IsOn();
            machines.Delete(machine);
            await unitOfWork.SaveChangesAsync();
            link.Forget(machineId);
            await TellAsync(wasOn);
            return true;
        }

        public async Task TellAdministratorsAsync()
        {
            var online = presence.Online().ToList();
            if (online.Count == 0)
                return;
            var grants = await permissionResolver.LoadAsync();
            var administrators = users.Where(u => online.Contains(u.Id) && !u.Isdeleted).ToList()
                .Where(u => grants.Has(u, PermissionCodes.Admin)).Select(u => u.Id).ToList();
            realtime.Send(administrators, new RealtimeEvent(AssistantNews.Changed, new { }));
        }

        // After a change of the rows: the administrators' page reads again, and when the assistant went on or off (wasOn:
        // before the change) everyone online hears it - their chat follows (AssistantNews.Switched).
        private async Task TellAsync(bool wasOn)
        {
            await TellAdministratorsAsync();
            var isOn = IsOn();
            if (isOn != wasOn)
                realtime.Send(presence.Online(), new RealtimeEvent(AssistantNews.Switched, new { isOn }));
        }

        // An administrator's change of the row: saved, told to the computer and to the other administrators.
        private async Task<ServiceResult<AssistantStatusDto>> ChangeAsync(Guid machineId, Action<AssistantMachine> change)
        {
            if (machines.Where(m => m.Id == machineId).FirstOrDefault() is not { } machine)
                return Fail(NotFound, HttpStatusCode.NotFound);
            var wasOn = IsOn();
            change(machine);
            machines.Update(machine);
            await unitOfWork.SaveChangesAsync();
            await link.ChangedAsync(machineId);
            await TellAsync(wasOn);
            return ServiceResult<AssistantStatusDto>.Success(Status());
        }

        private AssistantStatusDto Status()
        {
            var rows = machines.Where(m => true).OrderBy(m => m.Createdat).ToList();
            return new AssistantStatusDto
            {
                Name = assistant.Value.Name,
                IsOn = rows.Any(m => m.Ison),
                Machines = rows.Select(m => DtoOf(m, link.StateOf(m.Id))).ToList(),
                AppUrl = link.AppUrl
            };
        }

        private static AssistantMachineDto DtoOf(AssistantMachine machine, MachineLive live)
        {
            var graphics = live.Gpus.Select(g => g.MemoryGb ?? 0).DefaultIfEmpty(0).Max();
            return new AssistantMachineDto
            {
                Id = machine.Id,
                Name = machine.Name,
                IsOn = machine.Ison,
                Model = machine.Model,
                State = StateOf(machine, live),
                Connected = live.Connected,
                LastSeenAt = live.Connected ? null : live.LastSeen,
                AppVersion = live.App,
                OllamaVersion = live.Ollama,
                MemoryGb = live.MemoryGb,
                Gpus = live.Gpus.Select(g => new AssistantGpuDto { Name = g.Name, MemoryGb = g.MemoryGb }).ToList(),
                DiskFreeGb = live.DiskFreeGb,
                Models = live.Models.Select(m => new AssistantModelDto { Name = m.Name, SizeGb = m.SizeGb }).ToList(),
                Download = live.Pull is { } pull ? new AssistantDownloadDto { Model = pull.Model, Completed = pull.Completed, Total = pull.Total } : null,
                TokensPerSecond = live.TokensPerSecond,
                MeasuredAt = live.MeasuredAt,
                Problem = live.Connected ? live.Problem : null,
                Suggested = AssistantMachineRules.Suggested.Select(s => new AssistantSuggestionDto
                {
                    Name = s.Name,
                    SizeGb = s.SizeGb,
                    MemoryGb = s.MemoryGb,
                    Note = s.Note,
                    Fits = AssistantMachineRules.Fits(s.MemoryGb, live.MemoryGb, graphics),
                    OnDisk = live.Models.Any(m => AssistantMachineRules.SameModel(m.Name, s.Name))
                }).ToList()
            };
        }

        /// <summary>What a computer is doing, as the page says it - the one rule (AssistantMachineDto.State).</summary>
        public static string StateOf(AssistantMachine machine, MachineLive live) =>
            !live.Connected ? MachineStates.Offline
            : !machine.Ison ? MachineStates.Off
            : live.Problem is not null ? MachineStates.Failed
            : live.Pull is not null ? MachineStates.Downloading
            : machine.Model is null ? MachineStates.NoModel
            : AssistantMachineRules.SameModel(live.Ready, machine.Model) ? MachineStates.Ready
            : MachineStates.Loading;

        private static ServiceResult<AssistantStatusDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<AssistantStatusDto>.Fail(message, status);
    }

    public static class MachineStates
    {
        public const string Offline = "Offline", Off = "Off", Failed = "Failed", Downloading = "Downloading",
            NoModel = "NoModel", Loading = "Loading", Ready = "Ready";
    }
}
