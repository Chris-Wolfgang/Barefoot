type: fix

A digest subject is never longer than the 200 characters that are stored: a long search name is cut, with an ellipsis, and the match count and the price are kept. Before, a search with a name over about 165 characters would have had a subject too long to store.
