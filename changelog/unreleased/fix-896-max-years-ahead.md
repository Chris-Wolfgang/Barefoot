type: fix

A search whose one-time check-in window ends more than 2 years after today is refused when it is saved, previewed or made Active, with `search.window_too_far_ahead` on the last check-in date. Before, a window as far out as 9999-12-31 was accepted and then expanded to nothing. The editor shows the same error before it asks the API. Today is the UTC date of the server's clock.
