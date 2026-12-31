// Agent helper: runs single tests by reflection and prints the first failure message of each. Plan.Go
using System; using System.Linq; using System.Reflection;
public static class Plan
{
    public static string Go()
    {
        var a = AppDomain.CurrentDomain.GetAssemblies().First(x => x.GetTypes().Any(t => t.FullName == "NeonDash.Tests.WeatherTests")); string r = "";
        foreach (var (c, m) in new[] { ("PickupTests", "NoCoinIsEverInsideAnObstacle"), ("WeatherTests", "StreetEventsAreFair") })
            for (int s = 1; s < 5; s++) { var t = a.GetType("NeonDash.Tests." + c); try { t.GetMethod(m).Invoke(Activator.CreateInstance(t), new object[] { s }); } catch (TargetInvocationException e) { r += c + s + ": " + e.InnerException.Message.Replace("\n", " ") + "\n"; } }
        return r;
    }
}
