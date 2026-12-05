type: fix

The description of a scraped room says how the scraper reports a room whose level it did not read: with an empty text, which the API stores as no level. Before, the contract gave no way to say it, while everything after it treated the level as possibly missing.
