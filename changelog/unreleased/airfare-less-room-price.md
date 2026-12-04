type: fix

The airfare stored for a round trip is the total on its card less the price of the room that total includes, as the design says. Before, the whole room-and-flights total was stored as the airfare, so a digest would have counted the room twice. The room is the one with the card's category code at the resort the flight lookup was made through; a round trip whose room has no price there is not stored, because a room without a price is not available.
