---
name: ui-uitk
description: Implement and validate this Unity game's runtime UI Toolkit screens and Android touch layouts. Use for UXML, USS, UIElements controllers, Safe Area, localization or interaction changes.
---

# TCG UI Toolkit

Build responsive portrait game UI without weakening this repository's release, testing, or workspace safeguards.

## Scope

Use the current request, applicable AGENTS.md and approved task to determine scope. Read the project HANDOFF.md only when recovery is needed; [vibe-coding](../vibe-coding/SKILL.md) covers shared implementation, Git routing and validation. This skill adds UI-specific constraints.

This skill is adapted for a Unity-dependent project from Unity Technologies' `ui-uitk` skill at commit `af3648673f865e0a36e8a13dae1cf2e60d6afd3a`. See `LICENSE.md`.

## Workflow

1. Inspect the affected UXML, USS, presenter and direct call sites; read PanelSettings and tests when their behavior is involved. Reuse current context already supplied.
2. Read `references/mobile-runtime-contract.md` before changing layouts, interaction components, initialization states, or validation.
3. Preserve existing stable assets and shared styles. Make the smallest coherent slice; do not rewrite unrelated screens.
4. Put durable appearance in USS and structure in UXML. Use C# for behavior, runtime data, accessibility state, localization, and measured geometry such as Safe Area insets.
5. Initialize navigation, localized page structure, and recoverable states before asynchronous content loading.
6. Validate imports/compilation, focused tests, relevant PlayMode paths, layout contracts, and the actual diff. Build an Android candidate only when the changed boundary requires it.

## Structure and styling

- Use camelCase element names and kebab-case USS classes. Follow established project paths and naming when they differ.
- Reuse shared styles, icons, PanelSettings, and components before creating new ones.
- Keep one intentional root container per UXML document and link stylesheets explicitly.
- Do not use inline `style="..."` in UXML. Avoid `element.style.*` for durable appearance; permit it only for genuinely runtime-computed geometry or state that cannot be represented by class changes.
- Prefer `flex-grow`, `flex-shrink`, min/max constraints, wrapping, and scroll containers over fixed screen dimensions.
- Treat `1000 x 2000` only as a design reference. Never crop a Camera or constrain the root to force that aspect ratio.
- Let backgrounds extend edge-to-edge while keeping controls and essential text inside the shared Safe Area container.
- Explicitly enable wrapping for variable-length text. Test English, Chinese, and Japanese strings plus enlarged font settings.
- Keep primary touch targets at least approximately 48 dp and provide pressed, disabled, loading, and focus-visible feedback.

## USS constraints

Unity USS is not browser CSS. Do not use unsupported browser features such as:

- `gap`, `z-index`, `box-shadow`, `filter`, `outline`, or CSS gradient functions
- border shorthand, attribute selectors, or structural selectors such as `:nth-child`
- external URL assets or `UnityDefaultRuntimeTheme.tss`
- arbitrary values in `transition-property`; omit it or use only supported keywords

Use separate border properties, explicit classes, hierarchy order, nested visual elements, Painter2D/custom elements, and `project://database/Assets/...` references as appropriate. Put transitions on base selectors, not only pseudo-states.

## Android interaction rules

- For player-facing primary controls, prefer the project's proven `VisualElement + Label` interaction pattern over native `Button` when the Android renderer path is affected.
- Do not animate a root background/border through `:active` on the known-problematic path. Apply pressed feedback to a label or dedicated overlay and keep the root background stable.
- Route click sound and optional haptics through existing settings-aware services.
- Respect reduced-motion settings: replace large movement with a short fade or immediate state change.
- Verify repeated press/release, disabled/re-enabled, navigation away/back, and Android rendering whenever a shared button changes.

## Validation

Do not rely only on visual inspection or ask the user to validate changes that can be checked locally.

- For implementation changes, verify Unity compilation/import and focused EditMode or PlayMode behavior. Reuse current results when their inputs have not changed; documentation-only edits need reference/consistency checks.
- For layout, text geometry, Safe Area, or shared-container changes, cover narrow, standard, and tall portrait sizes plus representative Safe Area insets.
- For changed content loading, state transitions, or recovery behavior, exercise the affected zero-content, offline, loading, success, and recoverable-error paths.
- For text or layout changes, confirm localized long text wraps without hiding actions; for navigation or recovery changes, confirm navigation remains usable during failures.
- Check Console/import logs, missing references, GUID/meta integrity, `git diff --check`, and scoped `git status`.
- For Safe Area, PanelSettings, Android renderer, or touch-path changes, verify with one Android candidate and current-device evidence before calling the mobile result complete.

Report exactly what was automated and what still requires a physical device.
