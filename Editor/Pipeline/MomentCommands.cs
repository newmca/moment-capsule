using MomentCapsule.Panel;
using Unity.Pipeline.Commands;

namespace MomentCapsule.Commands
{
    /// The `moment` command group. Compiled only where Unity Pipeline 1.0.0 or later is
    /// installed. Thin: the listing and the description come from `MomentLibrary`, as the
    /// panel's do.
    internal static class MomentCommands
    {
        private const string Group = "moment";

        [CliGroupCommand(
            Group,
            "List the saved moments, newest first: id, creation time, note, stretch note count and folder.",
            Effect = CommandEffect.ReadOnly,
            Tags = new[] { "capture" })]
        internal static ExitCode List(
            CommandContext cmd,
            [CliArg("limit", "Most moments to list; 0 lists all.")] int limit = 0)
        {
            foreach (MomentRow row in MomentPaths.Library().Rows(limit))
            {
                cmd.Result.WriteRecord(new
                {
                    id = row.Id,
                    createdUtc = row.Manifest.createdUtc,
                    note = row.Manifest.note,
                    stretchNotes = row.StretchCount,
                    folder = row.Directory,
                });
            }

            return ExitCode.Success;
        }

        [CliGroupCommand(
            Group,
            "Show one moment: its index with every file path made absolute. Without an id, the newest moment.",
            Effect = CommandEffect.ReadOnly,
            Tags = new[] { "capture" })]
        internal static ExitCode Get(
            CommandContext cmd,
            [CliArg("id", "The moment's id, as `moment list` prints it; the newest moment when left out.")] string id = null)
        {
            MomentLibrary library = MomentPaths.Library();
            bool newest = string.IsNullOrEmpty(id);
            MomentRow row = newest ? library.Newest() : library.Find(id);
            if (row == null)
            {
                cmd.Log.Error(newest ? "No moments saved yet." : "No moment with id '" + id + "'.");
                return ExitCode.NotFound;
            }

            cmd.Result.Write(library.Describe(row));
            return ExitCode.Success;
        }
    }
}
