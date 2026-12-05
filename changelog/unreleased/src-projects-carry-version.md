type: fix

Every `src/` project carries a `<Version>`, as the delivery process says it does. It is `0.0.0`, a build of no release, until the first release sets it. Before, every assembly, `bf-maint` included, was built as 1.0.0, and a first release would have failed where the tag is compared with the project version.
