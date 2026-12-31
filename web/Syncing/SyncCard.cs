using CampaignLoom.Syncing;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace CampaignLoom.Web;

/// <summary>The part of the page "Where it is saved" about one kind of place, with what all of them need.</summary>
public abstract class SyncCard : ComponentBase, IDisposable
{
    [Inject] protected Shelf Shelf { get; set; } = null!;
    [Inject] protected Syncs Syncs { get; set; } = null!;
    [Parameter, EditorRequired] public string Slug { get; set; } = "";

    protected bool busy;
    protected string? problem, notice;

    protected abstract string Service { get; }
    protected SyncLink? Link => Shelf.Of(Slug)?.To(Service);

    protected override void OnInitialized() { Shelf.Changed += Again; Syncs.Changed += Again; }
    public virtual void Dispose() { Shelf.Changed -= Again; Syncs.Changed -= Again; }
    protected void Again() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Does something the GM asked for, and tells them what went wrong.</summary>
    protected async Task Do(Func<Task> what)
    {
        if (busy) return;
        (busy, problem, notice) = (true, null, null);
        try { await what(); }
        catch (SyncException e) { problem = e.Message; }
        catch (JSException) { problem = "The browser didn't do that. Try again."; }
        finally { busy = false; }
    }
}
