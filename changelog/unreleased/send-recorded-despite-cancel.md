type: fix

A digest that went out is recorded as sent even when the request is cancelled right after the message was accepted. Before, such a delivery stayed waiting and the next send mailed it a second time.
