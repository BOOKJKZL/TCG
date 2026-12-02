using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gacha.Presentation
{
    // Explicit registration only: names, labels and arbitrary visual-tree nodes are never inferred as semantics.
    public static class MobileAccessibility
    {
        private static MobileAccessibilitySession session;
        private static MobileAccessibilitySession Session => session ?? (session = new MobileAccessibilitySession());
        public static IDisposable RegisterScreen(VisualElement root, string semanticId, int priority = 0) =>
            Session.RegisterScreen(root, semanticId, priority);
        public static IDisposable RegisterModal(VisualElement root, string semanticId, Func<bool> isVisible, Func<bool> dismiss = null) =>
            Session.RegisterModal(root, semanticId, isVisible, dismiss);
        public static IDisposable RegisterButton(VisualElement root, string semanticId, Func<string> label,
            Func<bool> canActivate, Func<bool> selected, Func<bool> loading, Func<bool> activate, Func<string> value = null) =>
            Session.RegisterButton(root, semanticId, label, canActivate, selected, loading, activate, value);
        public static IDisposable RegisterText(VisualElement root, string semanticId, Func<string> label,
            bool heading = false, VisualElement before = null) =>
            Session.RegisterText(root, semanticId, label, heading, before);
        public static IDisposable RegisterSearch(TextField field, string semanticId) =>
            Session.RegisterSearch(field, semanticId);
        public static IDisposable RegisterChoice(DropdownField field, string semanticId) =>
            Session.RegisterChoice(field, semanticId);
        public static IDisposable RegisterToggle(MobileActionControl action, string semanticId) =>
            Session.RegisterToggle(action, semanticId);
        public static IDisposable RegisterToggle(Toggle toggle, string semanticId, Func<string> label,
            Func<string> itemId = null, Func<string> value = null) =>
            Session.RegisterToggle(toggle, semanticId, label, itemId, value);
        public static IDisposable RegisterListPosition(ListView list, string semanticId, Func<string> label) =>
            Session.RegisterListPosition(list, semanticId, label);
        public static IDisposable RegisterScrollPosition(ScrollView scroll, string semanticId, Func<string> label) =>
            Session.RegisterScrollPosition(scroll, semanticId, label);
        public static IDisposable RegisterItem(MobileActionControl action, string semanticId, Func<string> itemId,
            Func<string> label, Func<string> value = null) =>
            Session.RegisterItem(action, semanticId, itemId, label, value);
        public static IDisposable RegisterItem(VisualElement root, string semanticId, Func<string> itemId,
            Func<string> label, Func<string> value, Func<bool> enabled, Func<bool> selected, Func<bool> activate) =>
            Session.RegisterItem(root, semanticId, itemId, label, value, enabled, selected, activate);
        public static void Refresh() => session?.Refresh();
        public static bool RequestFocus(string semanticId) => session?.RequestFocus(semanticId) == true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntimeState()
        {
            session?.Dispose();
            session = null;
        }
    }

    public sealed class MobileAccessibilitySession : IDisposable
    {
        private sealed class Scope : IDisposable
        {
            public MobileAccessibilitySession Owner;
            public VisualElement Root;
            public string LocalId;
            public string Id;
            public bool Modal;
            public int Priority;
            public Func<bool> Visible;
            public Func<bool> Dismiss;
            public bool Attached;
            public bool WasVisible;
            public long Order;
            public bool Disposed;
            public void Attach(AttachToPanelEvent _) { Attached = true; Owner.EnsurePoll(); Owner.Refresh(); }
            public void Detach(DetachFromPanelEvent _) { Attached = false; Owner.EnsurePoll(); Owner.Refresh(); }
            public void Dispose() => Owner.Remove(this);
        }

        private sealed class Registration : IDisposable
        {
            public MobileAccessibilitySession Owner;
            public VisualElement Root;
            public string LocalId;
            public string Id;
            public Func<string> Label;
            public Func<string> Value;
            public Func<bool> CanActivate;
            public Func<bool> Selected;
            public Func<bool> Loading;
            public Func<bool> Activate;
            public Func<int, bool> Adjust;
            public Func<string> ItemId;
            public MobileAccessibilityRole Role;
            public bool Attached;
            public bool Disposed;
            public IVisualElementScheduledItem FocusRefresh;
            public void Attach(AttachToPanelEvent _) { Attached = true; Owner.Refresh(); }
            public void Detach(DetachFromPanelEvent _) { Attached = false; Owner.Refresh(); }
            public void Dispose() => Owner.Remove(this);
        }

        private readonly List<Scope> scopes = new List<Scope>();
        private readonly List<Registration> registrations = new List<Registration>();
        private readonly Dictionary<string, Registration> current = new Dictionary<string, Registration>(StringComparer.Ordinal);
        private readonly Func<VisualElement, Rect> frameProvider;
        private VisualElement pollRoot;
        private IVisualElementScheduledItem poll;
        private long activationOrder;
        private bool refreshing;
        private bool disposed;

        public MobileAccessibilitySession(bool connectToPlatform = true, Func<VisualElement, Rect> frameProvider = null)
        {
            this.frameProvider = frameProvider ?? MobileAccessibilityGeometry.OverlayFrame;
            Native = new MobileAccessibilityNativeHierarchy(Frame, TryActivate, Focus, DismissModal, connectToPlatform, TryAdjust);
        }

        public MobileAccessibilityModel Model { get; } = new MobileAccessibilityModel();
        public MobileAccessibilityNativeHierarchy Native { get; }

        public IDisposable RegisterScreen(VisualElement root, string semanticId, int priority = 0) =>
            AddScope(root, semanticId, false, priority, null, null);
        public IDisposable RegisterModal(VisualElement root, string semanticId, Func<bool> isVisible, Func<bool> dismiss = null) =>
            AddScope(root, semanticId, true, 0, isVisible ?? throw new ArgumentNullException(nameof(isVisible)), dismiss);

        public IDisposable RegisterButton(VisualElement root, string semanticId, Func<string> label,
            Func<bool> canActivate, Func<bool> selected, Func<bool> loading, Func<bool> activate, Func<string> value = null)
        {
            if (canActivate == null || activate == null)
                throw new ArgumentNullException(canActivate == null ? nameof(canActivate) : nameof(activate));
            return Add(root, semanticId, label, MobileAccessibilityRole.Button, canActivate, selected, loading, activate, value);
        }

        public IDisposable RegisterText(VisualElement root, string semanticId, Func<string> label,
            bool heading = false, VisualElement before = null) =>
            Add(root, semanticId, label, heading ? MobileAccessibilityRole.Heading : MobileAccessibilityRole.Text,
                null, null, null, null, null, before: before);

        public IDisposable RegisterSearch(TextField field, string semanticId) =>
            Add(field, semanticId, () => field.label, MobileAccessibilityRole.Search,
                () => field.enabledInHierarchy && !field.isReadOnly, null, null, () =>
                {
                    if (field.panel == null) return false;
                    MobileAccessibilityGeometry.RevealInScrollViews(field);
                    (field.Q(className: TextField.inputUssClassName) ?? field).Focus();
                    return true;
                }, () => field.isPasswordField ? null : field.value);

        public IDisposable RegisterChoice(DropdownField field, string semanticId) =>
            Add(field, semanticId, () => field.label, MobileAccessibilityRole.Adjustable,
                () => field.enabledInHierarchy && field.choices.Count > 1, null, null, null,
                () => field.value, adjust: direction =>
                {
                    int next = MobileAccessibilityAdjustment.ChoiceIndex(field.index, field.choices.Count, direction);
                    if (next == field.index) return false;
                    field.index = next;
                    return true;
                });

        public IDisposable RegisterToggle(MobileActionControl action, string semanticId) =>
            Add(action.Root, semanticId, () => action.Label.text, MobileAccessibilityRole.Toggle,
                () => action.IsAvailable, () => action.IsSelected, () => action.IsLoading, action.TryActivate, null);

        public IDisposable RegisterToggle(Toggle toggle, string semanticId, Func<string> label,
            Func<string> itemId = null, Func<string> value = null) =>
            Add(toggle, semanticId, label, MobileAccessibilityRole.Toggle, () => toggle.enabledInHierarchy,
                () => toggle.value, null, () => { toggle.value = !toggle.value; return true; }, value, itemId: itemId);

        public IDisposable RegisterListPosition(ListView list, string semanticId, Func<string> label) =>
            RegisterScrollPosition(list.Q<ScrollView>(), semanticId, label);

        public IDisposable RegisterScrollPosition(ScrollView scroll, string semanticId, Func<string> label)
        {
            Scroller scroller = scroll.verticalScroller;
            return Add(scroller, semanticId, label, MobileAccessibilityRole.Adjustable,
                () => scroll.enabledInHierarchy && scroller.highValue > scroller.lowValue, null, null, null,
                () => MobileAccessibilityAdjustment.ScrollPercentage(scroller.value, scroller.lowValue, scroller.highValue),
                adjust: direction =>
                {
                    float next = MobileAccessibilityAdjustment.ScrollPage(scroller.value, scroller.lowValue,
                        scroller.highValue, scroll.contentViewport.layout.height, direction);
                    if (next == scroller.value) return false;
                    scroller.value = next;
                    return true;
                });
        }

        public IDisposable RegisterItem(MobileActionControl action, string semanticId, Func<string> itemId,
            Func<string> label, Func<string> value = null) =>
            Add(action.Root, semanticId, label, MobileAccessibilityRole.Button,
                () => action.IsAvailable, null, () => action.IsLoading, action.TryActivate, value,
                itemId: itemId ?? throw new ArgumentNullException(nameof(itemId)));

        public IDisposable RegisterItem(VisualElement root, string semanticId, Func<string> itemId,
            Func<string> label, Func<string> value, Func<bool> enabled, Func<bool> selected, Func<bool> activate) =>
            Add(root, semanticId, label, MobileAccessibilityRole.Button, enabled, selected, null, activate, value,
                itemId: itemId ?? throw new ArgumentNullException(nameof(itemId)));

        private IDisposable AddScope(VisualElement root, string id, bool modal, int priority, Func<bool> visible, Func<bool> dismiss)
        {
            Validate(root, id);
            if (scopes.Any(scope => scope.Root == root))
                throw new ArgumentException("This root already owns an accessibility scope.", nameof(root));
            var scope = new Scope { Owner = this, Root = root, LocalId = id, Modal = modal,
                Priority = priority, Visible = visible, Dismiss = dismiss, Attached = root.panel != null };
            scopes.Add(scope);
            root.RegisterCallback<AttachToPanelEvent>(scope.Attach);
            root.RegisterCallback<DetachFromPanelEvent>(scope.Detach);
            EnsurePoll();
            try { Refresh(); }
            catch { Remove(scope); throw; }
            return scope;
        }

        private IDisposable Add(VisualElement root, string id, Func<string> label, MobileAccessibilityRole role,
            Func<bool> canActivate, Func<bool> selected, Func<bool> loading, Func<bool> activate, Func<string> value,
            Func<int, bool> adjust = null, Func<string> itemId = null, VisualElement before = null)
        {
            Validate(root, id);
            var entry = new Registration { Owner = this, Root = root, LocalId = id,
                Label = label ?? throw new ArgumentNullException(nameof(label)), Role = role, CanActivate = canActivate,
                Selected = selected, Loading = loading, Activate = activate, Value = value, Adjust = adjust,
                ItemId = itemId, Attached = root.panel != null };
            int index = before == null ? registrations.Count : registrations.FindIndex(candidate => candidate.Root == before);
            if (index < 0)
                throw new ArgumentException("The reading-order anchor must already be registered.", nameof(before));
            registrations.Insert(index, entry);
            root.RegisterCallback<AttachToPanelEvent>(entry.Attach);
            root.RegisterCallback<DetachFromPanelEvent>(entry.Detach);
            try { Refresh(); }
            catch { Remove(entry); throw; }
            return entry;
        }

        private void Validate(VisualElement root, string id)
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(MobileAccessibilitySession));
            if (root == null)
                throw new ArgumentNullException(nameof(root));
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("An explicit, stable semantic ID is required.", nameof(id));
        }

        private Scope NearestScope(VisualElement element)
        {
            for (VisualElement currentElement = element; currentElement != null; currentElement = currentElement.parent)
            {
                Scope scope = scopes.FirstOrDefault(candidate => !candidate.Disposed && candidate.Root == currentElement);
                if (scope != null)
                    return scope;
            }
            return null;
        }

        private string ScopeId(Scope scope)
        {
            if (scope == null)
                return null;
            if (!scope.Modal)
                return scope.LocalId;
            Scope parent = NearestScope(scope.Root.parent);
            string parentId = ScopeId(parent);
            return parentId == null ? null : parentId + "/" + scope.LocalId;
        }

        public void Refresh()
        {
            if (disposed || refreshing)
                return;
            refreshing = true;
            try
            {
                var layers = new List<MobileAccessibilityLayer>();
                foreach (Scope scope in scopes)
                {
                    scope.Id = ScopeId(scope);
                    if (scope.Id == null)
                        continue;
                    bool visible = scope.Attached && MobileAccessibilityGeometry.IsVisible(scope.Root) && (scope.Visible?.Invoke() ?? true);
                    if (visible && !scope.WasVisible)
                        scope.Order = ++activationOrder;
                    scope.WasVisible = visible;
                    layers.Add(new MobileAccessibilityLayer { Id = scope.Id, IsModal = scope.Modal, IsVisible = visible,
                        ParentId = scope.Modal ? ScopeId(NearestScope(scope.Root.parent)) : null,
                        Priority = scope.Priority, Order = scope.Order });
                }
                current.Clear();
                var data = new List<MobileAccessibilityNodeData>();
                foreach (Registration entry in registrations)
                {
                    Scope scope = NearestScope(entry.Root);
                    if (entry.Disposed || !entry.Attached || scope?.Id == null || !MobileAccessibilityGeometry.IsVisible(entry.Root))
                        continue;
                    string item = entry.ItemId?.Invoke();
                    if (entry.ItemId != null && string.IsNullOrWhiteSpace(item))
                        continue;
                    entry.Id = scope.Id + "/" + entry.LocalId + (item == null ? string.Empty : "/" + item);
                    if (current.TryGetValue(entry.Id, out Registration existing))
                    {
                        // ListView can briefly attach a replacement row before retiring the old row for this item.
                        if (entry.ItemId != null && existing.ItemId != null) continue;
                        throw new InvalidOperationException("Duplicate accessibility semantic ID: " + entry.Id);
                    }
                    current.Add(entry.Id, entry);
                    bool loading = entry.Loading?.Invoke() == true;
                    data.Add(new MobileAccessibilityNodeData { Id = entry.Id, ScopeId = scope.Id, Label = entry.Label(),
                        ItemGroupId = entry.ItemId == null ? null : entry.LocalId,
                        Role = entry.Role, CanActivate = entry.CanActivate?.Invoke() == true && !loading,
                        IsSelected = entry.Selected?.Invoke() == true, IsLoading = loading,
                        Value = loading ? CardUiText.Get("common.status.loading") : entry.Value?.Invoke() });
                }
                // A recycled visual row can be registered earlier than the row now above it.
                // Keep static controls in explicit order, and rows in current reading order.
                bool screenChanged = Model.Update(layers, data
                    .OrderBy(node => current[node.Id].ItemId != null)
                    .ThenBy(node => current[node.Id].ItemId == null ? 0f : current[node.Id].Root.worldBound.yMin)
                    .ThenBy(node => current[node.Id].ItemId == null ? 0f : current[node.Id].Root.worldBound.xMin));
                Native.Update(Model, screenChanged);
            }
            finally
            {
                refreshing = false;
            }
        }

        public bool TryActivate(string semanticId)
        {
            Refresh();
            if (disposed || !Model.Contains(semanticId) || !current.TryGetValue(semanticId, out Registration entry) ||
                entry.Disposed || entry.CanActivate?.Invoke() != true || entry.Loading?.Invoke() == true)
                return false;
            return entry.Activate?.Invoke() == true;
        }

        public bool TryAdjust(string semanticId, int direction)
        {
            Refresh();
            if (disposed || (direction != -1 && direction != 1) || !Model.Contains(semanticId) ||
                !current.TryGetValue(semanticId, out Registration entry) || entry.Disposed ||
                entry.CanActivate?.Invoke() != true)
                return false;
            return entry.Adjust?.Invoke(direction) == true;
        }

        public void Focus(string semanticId)
        {
            Refresh();
            if (disposed || !Model.Contains(semanticId) || !current.TryGetValue(semanticId, out Registration entry))
                return;
            Model.RememberFocus(semanticId);
            MobileAccessibilityGeometry.RevealInScrollViews(entry.Root);
            entry.FocusRefresh?.Pause();
            entry.FocusRefresh = entry.Root.schedule.Execute(Refresh);
        }

        public bool RequestFocus(string semanticId)
        {
            Refresh();
            Rect bounds = Frame(semanticId);
            if (bounds.width <= 0f || bounds.height <= 0f || !Model.RequestFocus(semanticId))
                return false;
            Native.Update(Model, true);
            return true;
        }

        public bool DismissModal()
        {
            Refresh();
            Scope top = scopes.FirstOrDefault(scope => scope.Id == Model.ActiveScopeId && scope.Modal);
            return !disposed && top?.Dismiss?.Invoke() == true;
        }

        private Rect Frame(string id) => !disposed && Model.Contains(id) && current.TryGetValue(id, out Registration entry)
            ? frameProvider(entry.Root) : Rect.zero;

        private void EnsurePoll()
        {
            VisualElement next = disposed ? null : scopes.LastOrDefault(scope => !scope.Disposed && scope.Attached)?.Root;
            if (next == pollRoot)
                return;
            poll?.Pause();
            poll = null;
            pollRoot = next;
            if (next != null)
                poll = next.schedule.Execute(Refresh).Every(100);
        }

        private void Remove(Registration entry)
        {
            if (entry.Disposed)
                return;
            entry.Disposed = true;
            entry.FocusRefresh?.Pause();
            entry.Root.UnregisterCallback<AttachToPanelEvent>(entry.Attach);
            entry.Root.UnregisterCallback<DetachFromPanelEvent>(entry.Detach);
            registrations.Remove(entry);
            Refresh();
        }

        private void Remove(Scope scope)
        {
            if (scope.Disposed)
                return;
            bool wasRefreshing = refreshing;
            refreshing = true;
            try
            {
                scope.Disposed = true;
                // Remove the whole scope atomically: children must never temporarily fall back to the page.
                foreach (Registration entry in registrations.Where(entry => scope.Root == entry.Root || scope.Root.Contains(entry.Root)).ToArray())
                    Remove(entry);
                foreach (Scope child in scopes.Where(child => child != scope && scope.Root.Contains(child.Root)).ToArray())
                    Remove(child);
                scope.Root.UnregisterCallback<AttachToPanelEvent>(scope.Attach);
                scope.Root.UnregisterCallback<DetachFromPanelEvent>(scope.Detach);
                scopes.Remove(scope);
            }
            finally { refreshing = wasRefreshing; }
            EnsurePoll();
            Refresh();
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            poll?.Pause();
            foreach (Scope scope in scopes.ToArray())
                Remove(scope);
            foreach (Registration entry in registrations.ToArray())
                Remove(entry);
            current.Clear();
            Native.Dispose();
            Model.Update(Array.Empty<MobileAccessibilityLayer>(), Array.Empty<MobileAccessibilityNodeData>());
        }
    }
}
