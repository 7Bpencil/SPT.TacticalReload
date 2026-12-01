
using System;
using System.Reflection;

var path = @"D:\_Game\EFT_4.0.13_FIKA\SPT-4.0.13-40087-2891fd4_Client.0.16.9.0.40087\EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll";
var asm = Assembly.LoadFrom(path);

var names = new[]
{
    "EFT.Player+FirearmController+AmmoPackReloadInternalOneChamberOperationClass",
    "EFT.Player+FirearmController+AmmoPackReloadInternalBoltOpenOperationClass"
};

foreach (var name in names)
{
    var type = asm.GetType(name);

    if (type == null)
        continue;

    Console.WriteLine($"\n========== {type.FullName} ==========");

    for (var current = type; current != null; current = current.BaseType)
    {
        Console.WriteLine($"\nTYPE: {current.FullName}");

        foreach (var field in current.GetFields(
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic |
            BindingFlags.DeclaredOnly))
        {
            Console.WriteLine($"FIELD: {field.FieldType.Name} {field.Name}");
        }
    }
}
