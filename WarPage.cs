using System.Windows;
using System.Windows.Controls;
using static AttendanceIsland.Look;

namespace AttendanceIsland;

/// <summary>The page of the animals' wars.</summary>
public partial class SettingsWindow
{
    void WarPage()
    {
        WarChoices W() => hub.Config.War;
        var next = Note("");
        void Say()
        {
            var now = DateTime.Now;
            next.Text = !hub.Config.ShowPets ? "الحيوانات مستخبية، فا مفيش حروب. ظهّرها من صفحة «عام»."
                : hub.Config.For(Screens.All().Count).All(w => !w.Shown || w.Pets.Count == 0) ? "مفيش حيوانات على الويدجتس، فا مفيش حروب."
                : !SystemParameters.ClientAreaAnimation ? "الحركة مقفولة في ويندوز، فا مفيش حروب."
                : !W().On ? "الحيوانات في هدنة مفتوحة."
                : hub.Campaign.Next(now) is { } at ? $"الحرب الجاية تقريباً الساعة {Clock(at.TimeOfDay)}."
                : "مفيش حروب تاني النهارده.";
        }
        Say();
        static bool Number(string text, int most, out int n) => int.TryParse(text, out n) && n >= 1 && n <= most;
        Add(Card(Title("حروب الحيوانات"),
            Row(Switch("الحيوانات تحارب", W().On, on => { Change(() => W().On = on, rebuild: false); Say(); })),
            Row(Label("كام حرب في اليوم", 130), Field("عدد الحروب", 54, W().PerDay.ToString(), t =>
            {
                if (!Number(t, WarChoices.Most, out int n)) return false;
                // Filled again only when the other number moves down too, as filling again would swallow a click on a button.
                Change(() => W().PerDay = n, rebuild: false, refill: n < W().Massive);
                Say();
                return true;
            }, 2), Label($"(من 1 لـ {WarChoices.Most})")),
            Row(Label("منهم حروب كبيرة", 130), Field("عدد الحروب الكبيرة", 54, W().Massive.ToString(), t =>
            {
                if (!Number(t, W().PerDay, out int n)) return false;
                Change(() => W().Massive = n, rebuild: false);
                Say();
                return true;
            }, 2), Label("(من 1 لعدد الحروب)")),
            Row(Button("جرّب حرب سريعة", () => war(false)), Button("جرّب الحرب الكبيرة", () => war(true))),
            next));
    }
}
