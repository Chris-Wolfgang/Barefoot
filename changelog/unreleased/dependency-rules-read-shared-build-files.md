type: internal

The architecture tests count the packages and shared frameworks a `Directory.Build.props` or `Directory.Build.targets` adds to every project under it, so the dependency rules and the package deny-list see a package that no project file names.
