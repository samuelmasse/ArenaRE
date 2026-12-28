namespace ArenaRE;

/// <summary>Groups the layered modals mounted by <see cref="AppModernControlsView"/>.</summary>
[App]
public class AppModernControlsModalViews(
    AppModernControlsActionModalView actionModal,
    AppModernControlsBindingModalView bindingModal,
    AppModernControlsCatalogModalView catalogModal,
    AppModernControlsModalsView modals)
{
    /// <summary>Mounts the Action, Binding Options, Input Catalog, Capture, Conflict, and Reset modals.</summary>
    public void Build(EntMut dim)
    {
        actionModal.Build(dim);
        bindingModal.Build(dim);
        catalogModal.Build(dim);
        modals.BuildAll(dim);
    }
}
