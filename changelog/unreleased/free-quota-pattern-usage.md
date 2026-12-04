type: fix

`bf-maint` exits `Usage` (4) for a free-quota message pattern that is well formed but uses a lookaround, a backreference or an atomic group. The pattern is run by the engine that cannot backtrack, which refuses those; the tool used to exit `Failed` (1) for them.
