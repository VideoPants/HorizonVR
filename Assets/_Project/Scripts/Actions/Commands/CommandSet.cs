using System.Collections.Generic;

namespace HorizonVR.Actions
{
    /// <summary>Verb → command lookup. Scenarios can replace a command without touching the validator.</summary>
    public sealed class CommandSet
    {
        readonly Dictionary<ActionVerb, IActionCommand> _commands = new Dictionary<ActionVerb, IActionCommand>();

        public CommandSet Register(IActionCommand command)
        {
            _commands[command.Verb] = command;
            return this;
        }

        public bool TryGet(ActionVerb verb, out IActionCommand command) => _commands.TryGetValue(verb, out command);

        public static CommandSet CreateDefault() => new CommandSet()
            .Register(new SelectCommand())
            .Register(new HighlightCommand())
            .Register(new MoveCommand())
            .Register(new RotateCommand())
            .Register(new InspectCommand())
            .Register(new HoldCommand())
            .Register(new DemonstrateCommand())
            .Register(new ConfirmCommand())
            .Register(new UseCommand());
    }
}
