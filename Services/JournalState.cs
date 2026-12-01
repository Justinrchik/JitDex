using System.Text.RegularExpressions;
using Microsoft.JSInterop;
namespace JitDexServer.Services;


public sealed class JournalState(Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider auth, PhotoStore store)
{
    private readonly List<Sighting> _sightings = [];
    public IReadOnlyList<Sighting> Sightings => _sightings;
    public bool LargeText { get; set; }
    public bool HighContrast { get; set; }
    public int SpeechRate { get; set; } = 100;
    public event Action? Changed;
    public void NotifyChanged() => Changed?.Invoke();

    public async Task<Guid?> OwnerAsync() => PhotoStore.Owner((await auth.GetAuthenticationStateAsync()).User);

    public async Task LoadAsync()
    {
        if (await OwnerAsync() is not Guid owner) return;
        var photos = await store.ListAsync(owner);
        _sightings.Clear();
        _sightings.AddRange(photos);
    }

    public async Task SetDescriptionAsync(Sighting item, AnimalIdentification description, CancellationToken token)
    {
        if (await OwnerAsync() is Guid owner)
            description = await store.SetDescriptionAsync(owner, Guid.Parse(item.Id), description, token);
        var index = _sightings.FindIndex(s => s.Id == item.Id);
        if (index >= 0) _sightings[index] = item with { Name = description.Name, Description = description.Description, NeedsName = false };
    }

    public async Task<bool> ConfirmRemovalAsync(Sighting item, IJSRuntime js)
    {
        if (item.IsExample || !await js.InvokeAsync<bool>("confirm", $"Remove {item.Name} and its photo from My Jits?")) return false;
        await RemoveAsync(item);
        if (item.ImageUrl.StartsWith("blob:", StringComparison.Ordinal))
            await js.InvokeVoidAsync("URL.revokeObjectURL", item.ImageUrl);
        return true;
    }

    private async Task RemoveAsync(Sighting item)
    {
        if (item.IsExample || !_sightings.Any(s => s.Id == item.Id)) return;
        if (!item.ImageUrl.StartsWith("blob:", StringComparison.Ordinal))
        {
            var owner = await OwnerAsync() ?? throw new InvalidOperationException("Sign in to remove this Jit.");
            await store.RemoveAsync(owner, Guid.Parse(item.Id));
        }
        _sightings.RemoveAll(s => s.Id == item.Id);
    }

    public Sighting Keep(string imageUrl, string fileName, string? description = null, string? name = null)
    {
        var sighting = new Sighting(Guid.NewGuid().ToString("N"), name ?? "Unidentified Jit", "", imageUrl,
            description ?? "",
            DateTimeOffset.Now, false, fileName);
        _sightings.Insert(0, sighting);
        return sighting;
    }

    public Sighting? Find(string? id) => _sightings.Concat(Examples).FirstOrDefault(s => s.Id == id);

    public static IReadOnlyList<Sighting> Examples { get; } =
    [
        new("demo-fox", "Red fox", "Vulpes vulpes", "images/fox.svg",
            "This resourceful Jit is a mammal with a russet coat, pointed ears and a bushy tail. Red foxes live in varied habitats, from woodland edges to urban green spaces.",
            new DateTimeOffset(2026, 10, 18, 9, 40, 0, TimeSpan.Zero), true, "red-fox.svg"),
        new("demo-heron", "Red", "Angry Birds", "images/red-bird.jpg",
            "This Jit is Red from Angry Birds, shown as a round red toy with thick black eyebrows, a yellow beak and a cream-colored belly.",
            new DateTimeOffset(2026, 10, 16, 8, 15, 0, TimeSpan.Zero), true, "red-bird.jpg"),
        new("demo-owl", "Barn owl", "Tyto alba", "images/owl.svg",
            "Recognizable by its pale, heart-shaped face, this nocturnal Jit is an owl that hunts over open ground. Soft feathers help it move quietly as it searches for small mammals.",
            new DateTimeOffset(2026, 10, 12, 18, 20, 0, TimeSpan.Zero), true, "owl.svg")
    ];
}

public sealed record Sighting(string Id, string Name, string ScientificName, string ImageUrl,
    string Description, DateTimeOffset CapturedAt, bool IsExample, string FileName, bool NeedsName = false)
{
    private static readonly Regex JitWord = new(@"\bJit\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public string DisplayName => JitWord.IsMatch(Name) ? JitWord.Replace(Name, "Jit") : $"{Name} Jit";
}








