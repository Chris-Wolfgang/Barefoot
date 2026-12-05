type: fix

A search is refused when it asks for more than 60 nights (`search.nights_too_many`), more than 20 adults, children or infants (`search.travellers_too_many`), or a one-time check-in window of more than 366 days (`search.window_too_long`). `run.min_lead_days` is between 0 and 365. Before, there were lower bounds only, and one search with an extreme number could make the planning of a run fail for every search.
