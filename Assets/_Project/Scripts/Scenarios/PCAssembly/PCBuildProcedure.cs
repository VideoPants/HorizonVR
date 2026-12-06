using HorizonVR.Actions;
using HorizonVR.Core;
using UnityEngine;
using static HorizonVR.Scenarios.PCAssembly.PCAssemblyIds;

namespace HorizonVR.Scenarios.PCAssembly
{
    /// <summary>
    /// The desktop PC build as data: CPU → RAM → motherboard into the case → power supply + fan → GPU + SSD → confirm.
    /// "Install" = move a part onto what it plugs into. Written to assets by the editor menu; the assets are the source
    /// of truth after that (same pattern as <see cref="Cooking.VegetableBowlRecipe"/>).
    /// </summary>
    public static class PCBuildProcedure
    {
        public const string Id = "pc_build";

        public static RecipeDefinition Build()
        {
            var recipe = ScriptableObject.CreateInstance<RecipeDefinition>();
            recipe.id = Id;
            recipe.name = "PCBuild";
            recipe.displayName = "Desktop PC build";
            foreach (var (id, _) in Parts) recipe.ingredientIds.Add(id);
            recipe.minutes = 10;

            var cpu = Install("install_cpu", "Seat the CPU in the motherboard socket.", Motherboard, new[] { Cpu });
            cpu.hint = "Put the CPU on the motherboard.";
            var ram = Install("install_ram", "Click both RAM sticks into the motherboard slots.", Motherboard, RamSticks, "install_cpu");
            var board = Install("mount_motherboard", "Mount the motherboard in the PC case.", Case, new[] { Motherboard }, "install_ram");
            var power = Install("install_power", "Fit the power supply and the case fan in the case.", Case, CaseParts, "mount_motherboard");
            var cards = Install("install_cards", "Install the graphics card and the SSD on the motherboard.", Motherboard, Cards, "mount_motherboard");

            var finish = StepDefinition.Create("finish", "Check the build and confirm the PC is done.", "install_power", "install_cards");
            finish.completeWhen.Add(StepCondition.HaveFlag(ObjectFlags.Completed, Case));
            finish.gates.Add(ActionGate.For(ActionPattern.Of(ActionVerb.Confirm, null, Case)));
            finish.focusObjectIds.Add(Case);
            finish.demonstration = ActionPattern.Of(ActionVerb.Highlight, null, Case);
            recipe.steps.AddRange(new[] { cpu, ram, board, power, cards, finish });

            foreach (var host in new[] { Motherboard, Case })
                recipe.effects.Add(ActionEffect.SetFlag(ActionPattern.Of(ActionVerb.Move, host), EffectSubject.Target, ObjectFlags.Installed));
            recipe.effects.Add(ActionEffect.SetFlag(ActionPattern.Of(ActionVerb.Confirm, null, Case), EffectSubject.Target, ObjectFlags.Completed));

            recipe.expectedEndState.Add(StepCondition.InZone(Motherboard, Cpu, Ram1, Ram2, Gpu, Ssd));
            recipe.expectedEndState.Add(StepCondition.InZone(Case, Motherboard, PowerSupply, Fan));
            return recipe;
        }

        static StepDefinition Install(string id, string instruction, string host, string[] parts, params string[] requires)
        {
            var step = StepDefinition.Create(id, instruction, requires);
            step.completeWhen.Add(StepCondition.InZone(host, parts));
            step.gates.Add(ActionGate.For(ActionPattern.Of(ActionVerb.Move, host, parts)));
            step.focusObjectIds.AddRange(parts);
            step.focusObjectIds.Add(host);
            step.demonstration = ActionPattern.Of(ActionVerb.Move, host, parts[0]);
            return step;
        }

        /// <summary>Start state P0 as a plain world model (tests, offline checks).</summary>
        public static WorldModel BuildStartWorld()
        {
            var world = new WorldModel();
            foreach (var zone in new[] { Workbench, Motherboard, Case }) world.AddZone(zone);
            foreach (var (id, type) in Parts) world.AddObject(id, type, Workbench);
            return world;
        }
    }
}
