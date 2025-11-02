using System;
using System.Linq;
using System.Reflection;

class FindCrowdCode
{
    static void Main(string[] args)
    {
        string[] assemblies = {
            @"BepInEx\interop\FM.Graphics.dll",
            @"BepInEx\interop\FM.Match.dll",
            @"BepInEx\interop\FM.GamePlugin.dll"
        };

        string[] searchTerms = {
            "Crowd", "Spectator", "Audience", "Stadium",
            "Culling", "LOD", "Cinematic", "Replay",
            "Camera", "Quality", "Performance"
        };

        foreach (var asmPath in assemblies)
        {
            try
            {
                Console.WriteLine($"\n{'=',-70}");
                Console.WriteLine($"Searching: {asmPath}");
                Console.WriteLine($"{'=',-70}");

                var asm = Assembly.LoadFrom(asmPath);
                var types = asm.GetTypes();

                foreach (var term in searchTerms)
                {
                    var matchingTypes = types.Where(t =>
                        t.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        t.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    ).ToList();

                    if (matchingTypes.Any())
                    {
                        Console.WriteLine($"\n--- Types matching '{term}' ---");
                        foreach (var type in matchingTypes)
                        {
                            Console.WriteLine($"  {type.FullName}");

                            // Show interesting methods
                            var methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                                .Where(m => m.DeclaringType == type)
                                .Take(10);

                            foreach (var method in methods)
                            {
                                Console.WriteLine($"    - {method.Name}({string.Join(", ", method.GetParameters().Select(p => p.ParameterType.Name))})");
                            }

                            // Show interesting fields/properties
                            var fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                                .Where(f => f.DeclaringType == type)
                                .Take(5);

                            foreach (var field in fields)
                            {
                                Console.WriteLine($"    Field: {field.FieldType.Name} {field.Name}");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading {asmPath}: {ex.Message}");
            }
        }
    }
}
