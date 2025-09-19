using System.Net.Http;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Threading.Tasks;
using System.Diagnostics;
using static System.Net.WebRequestMethods;
using System.Text.Json.Nodes;

namespace DogApi.Tests;

[TestClass]
public class FactsEndpointTests
{
    private static readonly HttpClient _http = new()
    {
        BaseAddress = new System.Uri("https://dogapi.dog/api/v2/"),
        Timeout = System.TimeSpan.FromSeconds(15)
    };


    [TestMethod]
    public async Task GetOneFact()
    {
        HttpResponseMessage resp = null;
        resp = await _http.GetAsync("facts?limit=1");
        Assert.IsTrue(resp.IsSuccessStatusCode, $"HTTP {(int)resp.StatusCode}");

        // Volitelně zkontroluj Content-Type (JSON:API většinou obsahuje 'json')
        var ctype = resp.Content.Headers.ContentType?.MediaType ?? "";
        StringAssert.Contains(ctype, "json");

        var json = await resp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);

        var data = doc.RootElement.GetProperty("data");
        Assert.AreEqual(JsonValueKind.Array, data.ValueKind, "Očekávám 'data' jako pole.");
        Assert.IsTrue(data.GetArrayLength() >= 1, "Očekávám aspoň jeden záznam.");

        var attributes = data[0].GetProperty("attributes");
        var body = attributes.GetProperty("body").GetString();
        Assert.IsFalse(string.IsNullOrWhiteSpace(body), "Fact 'body' nesmí být prázdný.");
    }

    [TestMethod]
    public async Task GetMultipleFacts()
    {
        const int limit = 3;
        using var resp = await _http.GetAsync($"facts?limit={limit}");
        resp.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        var len = doc.RootElement.GetProperty("data").GetArrayLength();

        Assert.IsTrue(len > 0, "Mělo by přijít aspoň něco.");
        Assert.IsTrue(len <= limit, $"Počet záznamů by neměl přesáhnout {limit}.");
    }

    [TestMethod]
    public async Task VerifyNoDuplicitFacts()
    {
        var json = await _http.GetStringAsync("https://dogapi.dog/api/v2/facts?limit=3");
        var node = JsonNode.Parse(json)!;

        List<string> facts =
            node["data"]!.AsArray()
                .Select(n => (string?)n?["attributes"]?["body"])
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Cast<string>()
                .ToList();

        List<string> IDS =
          node["data"]!.AsArray()
              .Select(n => (string?)n?["id"])
              .Where(s => !string.IsNullOrWhiteSpace(s))
              .Cast<string>()
              .ToList();

        bool OnlyFacts = node["data"]!.AsArray()
              .Select(n => (string?)n?["Type"])
              .Any(a => a != "fact");

        HashSet<string> factHash = new HashSet<string>(facts);
        HashSet<string> idHash = new HashSet<string>(IDS);
        Assert.IsTrue(OnlyFacts, "Api vrátila objekt jiného typu než je fact.");
        Assert.IsTrue(idHash.Count() == IDS.Count(), "Api vrátila duplicitní ID");
        Assert.IsTrue(factHash.Count() == facts.Count(), "Api vrátila duplicitní fakt");
    }
}
