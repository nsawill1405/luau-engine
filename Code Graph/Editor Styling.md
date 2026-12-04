---
title: Editor Styling
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Editor Styling

`App.axaml` defines the editor's dark color resources and shared control styles. Views compose those primitives into rounded panels, raised cards, pill-like status labels, accent buttons, active tool states, and the placeholder viewport. Shared interaction motion also lives there: brush transitions for hover/focus states and a small keyframed pulse used by viewport status elements. Keep visual changes centralized there before adding one-off colors to individual views.

## Links

- Styles the [[Editor Shell]] through shared brushes and control classes.
