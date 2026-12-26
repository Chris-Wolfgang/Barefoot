type: fix

Two resort snapshots that overlap can no longer give a resort a second open span: the one that saves second fails and stores nothing. A resort that already has two open spans no longer stops every resort refresh and the resort list; the span that began last is taken.
