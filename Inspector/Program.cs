using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.IO;

string game = Environment.GetEnvironmentVariable("SPT_GAME")!;
string managed = Path.Combine(game, "EscapeFromTarkov_Data", "Managed");

string[] dirs =
{
    managed,
    Path.Combine(game, "BepInEx", "core"),
    Path.Combine(game, "BepInEx", "plugins", "spt")
};

AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    foreach (var dir in dirs)
    {
        string path = Path.Combine(dir, name.Name + ".dll");
        if (File.Exists(path))
            return context.LoadFromAssemblyPath(path);
    }
    return null;
};

var asm = AssemblyLoadContext.Default.LoadFromAssemblyPath(
    Path.Combine(managed, "Assembly-CSharp.dll"));

string[] targets =
{
    "EFT.Player+FirearmController+AmmoPackReloadInternalBoltOpenOperationClass",
    "EFT.Player+FirearmController+AmmoPackReloadInternalOneChamberOperationClass",
    "AmmoPackReloadingClass",
    "WeaponPrefab"
};

foreach (string name in targets)
{
    var type = asm.GetType(name);
    Console.WriteLine($"\n========== {name} ==========");

    if (type == null)
    {
        Console.WriteLine("TYPE NOT FOUND");
        continue;
    }

    for (var current = type; current != null; current = current.BaseType)
    {
        Console.WriteLine($"\n--- TYPE: {current.FullName} ---");

        foreach (var field in current.GetFields(
            BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.DeclaredOnly))
        {
            Console.WriteLine(
                $"FIELD [{field.Attributes}]: {field.FieldType.FullName} {field.Name}");
        }

        foreach (var method in current.GetMethods(
            BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.DeclaredOnly))
        {
            string parameters = string.Join(", ",
                method.GetParameters().Select(p =>
                    $"{p.ParameterType.FullName} {p.Name}"));

            Console.WriteLine(
                $"METHOD [{method.Attributes}]: {method.ReturnType.FullName} {method.Name}({parameters})");
        }
    }
}

Console.WriteLine("\n========== Relevant members in Assembly-CSharp ==========");
var t = asm.GetType(
    "EFT.Player+FirearmController+AmmoPackReloadInternalBoltOpenOperationClass"
);




var weaponPrefab = asm.GetType("WeaponPrefab");

foreach (var field in weaponPrefab!.GetFields(
    BindingFlags.Public | BindingFlags.NonPublic |
    BindingFlags.Instance | BindingFlags.Static |
    BindingFlags.DeclaredOnly))
{
    Console.WriteLine($"FIELD: {field.FieldType.Name} {field.Name}");
}

var cacheMethod = weaponPrefab.GetMethod(
    "CacheInternalObjects",
    BindingFlags.Public | BindingFlags.NonPublic |
    BindingFlags.Instance | BindingFlags.DeclaredOnly
);

Console.WriteLine($"\nMETHOD: {cacheMethod}");

var cacheIL = cacheMethod?.GetMethodBody()?.GetILAsByteArray();
Console.WriteLine($"IL: {Convert.ToHexString(cacheIL ?? Array.Empty<byte>())}");






if (cacheIL != null)
{
    for (int i = 0; i <= cacheIL.Length - 4; i++)
    {
        int token = BitConverter.ToInt32(cacheIL, i);
        int table = (int)((uint)token >> 24);

        if (table is not (0x04 or 0x06 or 0x0A))
            continue;

        try
        {
            var member = cacheMethod!.Module.ResolveMember(token);
            if (member != null)
                Console.WriteLine($"IL[{i:X2}] {token:X8} {member.MemberType}: {member}");
        }
        catch { }
    }
}




Console.WriteLine("...................................");


var targetMethod = t.GetMethod(
    "OnShowAmmo",
    BindingFlags.Public | BindingFlags.NonPublic |
    BindingFlags.Instance | BindingFlags.DeclaredOnly
);

Console.WriteLine(targetMethod);
Console.WriteLine($"DeclaringType: {targetMethod?.DeclaringType}");
Console.WriteLine($"BaseDefinition: {targetMethod?.GetBaseDefinition()}");

var il = targetMethod?.GetMethodBody()?.GetILAsByteArray();
Console.WriteLine($"IL: {Convert.ToHexString(il ?? Array.Empty<byte>())}");

int[] tokens =
{
    0x04012932,
    0x04012935,
    0x0600C5B1,
    0x040128C1,
    0x060087E6
};

foreach (var token in tokens)
{
    try
    {
        var member = targetMethod!.Module.ResolveMember(token);
        Console.WriteLine($"{token:X8}  {member?.MemberType}  {member}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"{token:X8}  ERROR: {ex.GetType().Name}");
    }
}



var manager = asm.GetType("WeaponManagerClass");

foreach (var m in manager!.GetMethods(
    BindingFlags.Public | BindingFlags.NonPublic |
    BindingFlags.Instance | BindingFlags.DeclaredOnly))
{
    if (m.Name.Contains("Patron") || m.Name.Contains("Round") ||
        m.Name.Contains("Ammo") || m.Name.Contains("Destroy"))
        Console.WriteLine($"{m.ReturnType.Name} {m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name))})");
}



foreach (var m in manager!.GetMembers(
    BindingFlags.Public | BindingFlags.NonPublic |
    BindingFlags.Instance | BindingFlags.DeclaredOnly))
{
    if (m.Name.Contains("Weapon") || m.Name.Contains("Prefab"))
        Console.WriteLine($"{m.MemberType} {m.Name}");
}



var controller = asm.GetType("EFT.Player+FirearmController");

foreach (var m in controller!.GetMembers(
    BindingFlags.Public | BindingFlags.NonPublic |
    BindingFlags.Instance | BindingFlags.DeclaredOnly))
{
    if (m.Name.Contains("Weapon") || m.Name.Contains("Prefab"))
        if (m is FieldInfo f && m.Name == "weaponPrefab_0")
            Console.WriteLine($"{f.FieldType.FullName} {f.Name}");
}






var weapon = asm.GetType("EFT.InventoryLogic.Weapon");
var animator = asm.GetType("FirearmsAnimator");

foreach (var type in new[] { weapon, animator })
{
    Console.WriteLine($"\n--- {type?.FullName} ---");

    foreach (var m in type!.GetMethods(
        BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Instance | BindingFlags.DeclaredOnly))
    {
        if (m.Name.Contains("Magazine") || m.Name.Contains("MagType"))
            Console.WriteLine($"{m.ReturnType.Name} {m.Name}({string.Join(", ", Array.ConvertAll(m.GetParameters(), p => p.ParameterType.Name))})");
    }
}

