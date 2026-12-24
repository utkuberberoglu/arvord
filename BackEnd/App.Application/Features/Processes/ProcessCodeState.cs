namespace App.Application.Features.Processes
{
    /// <summary>
    /// Whether a process's latest code runs: files not running yet (saved a moment ago, being compiled)
    /// and compile errors (the last working code keeps running). Screens show both, so a value that stays
    /// empty or a rule that does nothing is never a silent surprise. Only a development machine has the
    /// source folder (LiveProcessCode); elsewhere the built code runs and nothing is pending (<see cref="NoPendingCode"/>).
    /// </summary>
    public interface IProcessCodeState
    {
        /// <summary>
        /// The files (relative to App.Processes, '/' separated), oldest first, then the ones deleted since the running code was
        /// built ("Paths/X.cs (deleted)": it still runs what they held); empty: all running.
        /// </summary>
        IReadOnlyList<string> PendingFor(Guid templateId);

        /// <summary>Why the latest code does not run ("File.cs(12): message"); the last working code runs meanwhile.</summary>
        IReadOnlyList<string> ErrorsFor(Guid templateId);
    }

    public sealed class NoPendingCode : IProcessCodeState
    {
        public IReadOnlyList<string> PendingFor(Guid templateId) => [];
        public IReadOnlyList<string> ErrorsFor(Guid templateId) => [];
    }

    /// <summary>The process's code state now: the screens' banner asks again while code is being compiled.</summary>
    public record ProcessCodeStateDto
    {
        public List<string> Pending { get; set; } = new();
        public List<string> Errors { get; set; } = new();
    }

    public interface IProcessCodeStateService
    {
        ServiceResult<ProcessCodeStateDto> Get(Guid templateId);
    }

    public class ProcessCodeStateService(IProcessCodeState state) : IProcessCodeStateService
    {
        public ServiceResult<ProcessCodeStateDto> Get(Guid templateId) =>
            ServiceResult<ProcessCodeStateDto>.Success(new ProcessCodeStateDto
            {
                Pending = state.PendingFor(templateId).ToList(),
                Errors = state.ErrorsFor(templateId).ToList()
            });
    }
}
