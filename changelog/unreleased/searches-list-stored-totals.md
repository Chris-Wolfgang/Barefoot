type: fix

The searches list and the Dashboard's Recent results read each search's cheapest total and change from the totals stored when the search was completed for its run, so a page is read in a fixed number of queries; a run still in progress, or a search changed since, is read as before.
