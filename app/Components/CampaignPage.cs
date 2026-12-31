using CampaignLoom.Campaigns;
using Microsoft.AspNetCore.Components;

namespace CampaignLoom.Components;

/// <summary>A page inside a campaign. It always works from the files, and follows changes to them.</summary>
public abstract class CampaignPage : ComponentBase, IDisposable
{
    [Inject] protected CampaignStore Store { get; set; } = null!;
    [Inject] protected Saver Saver { get; set; } = null!;
    [Inject] protected ThemeStore Tints { get; set; } = null!;
    [Inject] private Chat.ChosenAi Answering { get; set; } = null!;
    [Inject] protected NavigationManager Nav { get; set; } = null!;
    [Parameter] public string Slug { get; set; } = "";

    protected Campaign? campaign;

    protected override void OnInitialized()
    {
        Store.Changed += Refresh;
        // Names are drawn in colors that depend on the theme.
        Tints.Changed += Refresh;
        // The name of the AI is on many buttons.
        Answering.Changed += Show;
    }

    protected override void OnParametersSet() => Reload();
    protected virtual void Reload()
    {
        campaign = Store.Load(Slug);
        if (campaign is not { Closed: not null } || TakesClosed) return;
        // The first page says why it can't be opened.
        campaign = null;
        Nav.NavigateTo(Urls.Home, replace: true);
    }

    /// <summary>True for a page that also works for a campaign that can't be opened.</summary>
    protected virtual bool TakesClosed => false;

    private void Refresh() => _ = InvokeAsync(() => { Reload(); StateHasChanged(); });

    private void Show() => _ = InvokeAsync(StateHasChanged);

    public virtual void Dispose()
    {
        Store.Changed -= Refresh;
        Tints.Changed -= Refresh;
        Answering.Changed -= Show;
    }
}
