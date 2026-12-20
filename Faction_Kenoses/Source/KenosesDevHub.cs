using FoI;
using Verse;

namespace Kenoses
{
    /// <summary>
    /// Registers the Kenoses test menu in the shared FoI Core dev hub (single G+2 hotkey).
    /// The old Kenoses-only hotkey patch was removed: G+2 now opens the hub with
    /// "Стены поселений" and "Kenoses".
    /// </summary>
    [StaticConstructorOnStartup]
    public static class KenosesDevHub
    {
        static KenosesDevHub()
        {
            FoIDevHub.Register(new FoIDevMenuProvider
            {
                id = "kenoses",
                label = () => "Kenoses",
                description = () => "FoI_DevHub_KenosesDesc".Translate().ToString(),
                createWindow = () => new Dialog_KenosesTestMenu(),
                windowType = typeof(Dialog_KenosesTestMenu),
                order = 100
            });
        }
    }
}
