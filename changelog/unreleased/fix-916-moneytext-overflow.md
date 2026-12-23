type: fix

An amount of money too large to hold, such as a garbled price of 30 or more digits, now ends a lookup as "the price is not one amount in dollars" instead of an overflow error that was retried.
