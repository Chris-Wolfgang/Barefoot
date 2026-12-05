type: fix

The `find` text of the airport and resort lists ignores case on every field. Before, a code had to be typed in its exact case while a name did not on a database whose own collation ignores case, and the tests ran a third behaviour.
