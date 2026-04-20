using System;
using System.Linq;
using System.Reflection;
class P { static void Main() {
  foreach (var asm in new[]{"Azure.AI.Projects","Microsoft.Agents.AI","Microsoft.Agents.AI.Foundry","Microsoft.Extensions.AI","OpenAI"}) {
    try {
      var a = Assembly.Load(asm);
      foreach (var t in a.GetTypes().Where(x => x.Name.Contains("AIProjectClient") || x.Name.Contains("ChatClientAgent") || x.Name.EndsWith("Extensions"))) {
        foreach (var m in t.GetMethods(BindingFlags.Public|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly).Where(m => m.Name.Contains("Chat") || m.Name.Contains("OpenAI") || m.Name == "AsIChatClient" || m.Name == "AsAIAgent")) {
          var ps = string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name+" "+p.Name));
          Console.WriteLine(t.FullName+"."+m.Name+"("+ps+") -> "+m.ReturnType.Name);
        }
      }
    } catch (Exception ex) { Console.WriteLine(asm+": "+ex.Message); }
  }
}}
