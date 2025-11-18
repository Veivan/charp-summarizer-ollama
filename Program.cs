using Microsoft.Extensions.AI;           // ChatResponse type, etc.
using OllamaSharp;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.Extensions.DependencyInjection;
using Summarizer;                     // Secrets helper (see below)
using System.ComponentModel;            // Description attribute
using System.Text;
using System.Text.RegularExpressions;


// ---------- 1) Build Kernel with an IChatClient (Extensions.AI) ----------
//var apiKey = Summarizer.Secrets.ApiKey;
//var modelId = Summarizer.Secrets.ModelId ?? "gpt-5";
// if (string.IsNullOrWhiteSpace(apiKey)) { Console.Error.WriteLine("Set OPENAI_API_KEY."); return; }

// Ollama:
var builder = Kernel.CreateBuilder();
builder.Services.AddChatClient(new OllamaApiClient(new Uri("http://localhost:11434"), "llama3.2"));

//  OpenAI:
// builder.Services.AddOpenAIChatCompletion(model: "gpt-3.5-turbo",  apiKey: "<your-openai-key>");

// Semantic Kernel
var kernel = builder.Build();

/* Direct way
  var kernel = Kernel.CreateBuilder()
    .AddOpenAIChatClient(modelId, apiKey)   // SK registers an Extensions.AI IChatClient under the hood
    .Build();                               // (see SK + Extensions.AI "Better Together" docs)
*/

// ---------- 2) CLI args ----------
//if (args.Length == 0) { Console.Error.WriteLine("Usage: dotnet run -- <path-to>.cs"); return; }
var srcPath = @"C:\Work\repos\charp-summarizer\RcaAgent.cs"; //args[0];
Directory.CreateDirectory("out");
var baseName = Path.GetFileNameWithoutExtension(srcPath);

// ---------- 3) Import a tiny SK plugin that extracts symbols ----------
kernel.ImportPluginFromType<CodeParserPlugin>("Code");

var symbolsJson = await kernel.InvokeAsync<string>(
    kernel.Plugins["Code"]["GetSymbols"],
    new() { ["sourcePath"] = srcPath });

// ---------- 4) Create a prompt-as-function (SK orchestration) ----------
var summarizer = kernel.CreateFunctionFromPrompt("""
You are a meticulous C# explainer. You receive JSON data about a C# file 
with: namespace, classes[], methods[]. For each class and PUBLIC method:
- Write a factual 1–2 sentence summary (no speculation).
- For methods, if unknown intent, say "Unknown".

Here is the symbols JSON data:
{{$symbols}}

Return Markdown with sections:
# Summary for {{$fileName}}
## Classes
- **Name** — one-line summary
## Methods
### MethodName
`<signature>`
- one-line summary
- optional bullet list: parameters and their purpose (if inferable)
- Returns: one line
""");

// ---------- 5) Invoke and retrieve a *typed* ChatResponse (Extensions.AI) ----------
var chatResponse = await kernel.InvokeAsync<ChatResponse>(
    summarizer, new() { ["symbols"] = symbolsJson, ["fileName"] = baseName });

// ---------- 6) Save ----------
var md = chatResponse?.Text ?? "(no text)";
await File.WriteAllTextAsync($"out/{baseName}.SUMMARY.md", md, Encoding.UTF8);
Console.WriteLine($"Wrote out/{baseName}.SUMMARY.md");

// ====== SK plugin implementation (uses simple regex; swap to Roslyn later) ======
public sealed class CodeParserPlugin
{
    [KernelFunction, Description("Reads a C# file and returns JSON with classes and public methods")]
    public static string GetSymbols([Description("Path to a .cs file")] string sourcePath)
    {
        var text = File.ReadAllText(sourcePath);

        string? ns = Regex.Match(text, @"\bnamespace\s+([\w\.]+)")
                          .Groups
                          .Cast<Group>()
                          .Skip(1).FirstOrDefault()?.Value;

        var classes = Regex.Matches(text, @"\bpublic\s+(?:partial\s+)?class\s+(\w+)")
                           .Select(m => new { name = m.Groups[1].Value })
                           .Distinct()
                           .ToList();

        var methodMatches = Regex.Matches(
            text,
            @"\bpublic\s+(?:static\s+)?(?<ret>[\w<>\[\],\s\.]+?)\s+(?<name>\w+)\s*\((?<params>[^;{}]*)\)\s*(?:\{|=>)",
            RegexOptions.Multiline);

        var methods = methodMatches.Select(m => new
        {
            name = m.Groups["name"].Value,
            signature = m.Value.Trim(),
            @return = m.Groups["ret"].Value.Trim(),
            parameters = Regex.Matches(m.Groups["params"].Value, @"\b([\w\<\>\[\]\.]+)\s+(\w+)")
                              .Select(p => new { type = p.Groups[1].Value, name = p.Groups[2].Value })
                              .ToArray()
        })
        .GroupBy(x => x.signature).Select(g => g.First()).ToList();

        var payload = new
        {
            @namespace = ns,
            classes,
            methods
        };

        return System.Text.Json.JsonSerializer.Serialize(payload);
    }
}