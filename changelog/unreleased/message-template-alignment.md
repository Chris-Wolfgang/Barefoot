type: fix

An error code whose message template has a placeholder alignment that is not a number (`{0,x}`, `{0,}`, or a million and more) is refused when the code is constructed. Before, it was accepted and writing the message threw.
