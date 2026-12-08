// ConfigMigrationTests.cs - settings were grouped by functionality (D-074): a player's value must survive the move ...

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ChestDecor.Tests.Common;

namespace ChestDecor.Tests.Integration;

/// <summary>
///     Settings were grouped by functionality (D-074): a player's value must survive the move to the new section / key.
///     Uses a real BepInEx ConfigFile on a temp file (reached by reflection, the test project does not reference
///     BepInEx) and the built mod's ConfigMigration.
/// </summary>
[TestFixture]
public class ConfigMigrationTests
{
    [SetUp]
    public void MakeDir()
    {
        _dir = Path.Combine(Path.GetTempPath(), "chestdecor-cfg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    [TearDown]
    public void DeleteDir()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch (IOException)
        {
            // a temp folder that is still locked is left for the system to clean up
        }
    }

    private string _dir;

    private object NewConfig(string text)
    {
        string path = Path.Combine(_dir, "test.cfg");
        File.WriteAllText(path, text);
        var type = Type.GetType("BepInEx.Configuration.ConfigFile, BepInEx", true);
        return Activator.CreateInstance(type, path, true);
    }

    private static object Bind(object cfg, string section, string key, object def)
    {
        MethodInfo m = cfg.GetType().GetMethods().First(x =>
            x.Name == "Bind" && x.IsGenericMethod && x.GetParameters().Length == 4 &&
            x.GetParameters()[3].ParameterType == typeof(string));
        return m.MakeGenericMethod(def.GetType()).Invoke(cfg, new[] { section, key, def, "test" });
    }

    private static bool Move(object cfg, string oldSection, string oldKey, object entry)
    {
        MethodInfo move = ModAssembly.Type("ChestDecor.Configuration.ConfigMigration").GetMethod("Move",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        Type entryType = entry.GetType().GetGenericArguments()[0];
        return (bool)move.MakeGenericMethod(entryType).Invoke(null, new[] { cfg, oldSection, oldKey, entry });
    }

    private static object Value(object entry)
    {
        return entry.GetType().GetProperty("Value").GetValue(entry, null);
    }

    [Test]
    public void OldValue_IsKeptInTheNewPlace()
    {
        object cfg = NewConfig("[General]\n\nLive Preview = true\n\n[Camera]\n\nFree Camera = false\n");
        object live = Bind(cfg, "Colours", "Live Preview", false);
        object cam = Bind(cfg, "Camera", "Enable", true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Move(cfg, "General", "Live Preview", live), Is.True);
            Assert.That(Move(cfg, "Camera", "Free Camera", cam), Is.True);

            Assert.That(Value(live), Is.EqualTo(true), "Live Preview was on, it stays on in [Colours]");
            Assert.That(Value(cam), Is.EqualTo(false), "Free Camera was off, [Camera] Enable is off");
        }
    }

    [Test]
    public void NoOldValue_ChangesNothing()
    {
        object cfg = NewConfig("[General]\n\nShow Hover Hint = true\n");
        object live = Bind(cfg, "Colours", "Live Preview", false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Move(cfg, "General", "Live Preview", live), Is.False);
            Assert.That(Value(live), Is.EqualTo(false));
        }
    }

    [Test]
    public void NewValueAlreadySet_WinsOverTheOldOne()
    {
        object cfg =
            NewConfig("[General]\n\nLive Preview = true\n\n[Colours]\n\nLive Preview = false\n\n[Colours2]\n\nX = 1\n");
        object
            live = Bind(cfg, "Colours", "Live Preview",
                true); // default true, the file says false: the player already set the new entry

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Move(cfg, "General", "Live Preview", live), Is.False);
            Assert.That(Value(live), Is.EqualTo(false));
        }
    }
}
