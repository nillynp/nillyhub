# Suite interaction audit

The shared reference is the official [Ariakit Toolbar](https://ariakit.com/examples/toolbar), [Button](https://ariakit.com/examples/button), and [Tooltip](https://ariakit.com/examples/tooltip) examples. See [DESIGN.md](../DESIGN.md#57-shared-suite-interactions) for the visual states. These are native implementations of those patterns, not a React port.

| Surface | Audit finding and shared fix | Verification |
|---|---|---|
| NillyHub | Common WinForms button now paints interactive states and supplies hints for icon-only or truncated controls. Existing responsive header, menu, cards and dialogs stay in place. | Native layout regression probe, including button state rendering. |
| Batch, Calc, Clip, Code, Disk, Files, Font, Net, Note, QuickSnap, Search, Task, Uninstall and Zip | Each repo had a copy of the same WinForms `AkButton`, with uneven tooltip coverage. Sync the implementation from NillyHub and preserve richer hints already defined by each app. | Built all 14 with their existing framework references; checked that their button source matches the Hub. This is not a full visual test of every screen. |
| Media Lite | The WPF button template drew the shape but did not respond visually to hover or press. Use cached templates with the shared states, native tooltips and focus. Turn the central play artwork into a real control. Player and Recorder tabs share one Tab stop and use the arrow keys to switch. | Player and Recorder tested at three widths. Verified actual hover, appearance and dismissal of the tooltip using the system pointer. |
| View Pro and Doc Pro | Existing HTML buttons had hover styles and many title strings, but lacked a common keyboard focus and tooltip behavior. Both apps use identical local CSS and JS with no new library. | Both hosts built; Edge loaded both adapters. Browser test covers keyboard focus, pointer hover, leave, Escape, and disabled controls. |
| PC Manager & Tools | XAML button variants had different colors and incomplete focus styles. Share a base WPF focus and tooltip style across the existing variants; preserve semantic warning and success colors. | Loaded and measured the actual XAML at minimum window size, without running maintenance operations. |
| Shell AI | Uses a different native button renderer and had disparate tooltip instances. Match the focus, disabled, press and hint behavior in that renderer. Use the source repo, not the download-only mirror. | Built with existing framework dependencies. No AI, PowerShell, or API action invoked by the check. |

This pass standardizes the shared controls, not each screen's content. App-specific panels, third-party viewer widgets and custom-drawn interactions still require individual visual QA. A successful build or markup check is not a claim that every tool fits at every DPI.

## Local sync

Keep the sibling repos in a review checkout directory, not inside the installed suite. Run the scripts from NillyHub:

```powershell
.\scripts\Sync-WinFormsDesign.ps1 -CheckoutRoot $reviewRoot
.\scripts\Sync-WinFormsDesign.ps1 -CheckoutRoot $reviewRoot -Apply
.\scripts\Sync-WebDesign.ps1 -CheckoutRoot $reviewRoot
```

WPF, PC Manager XAML and Shell AI were updated in their respective local source checkouts. No release or installer changes are needed to review the design locally.
