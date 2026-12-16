type: internal

The operation binding test now also checks the other half of ADR 0010 §4: every operation in the committed OpenAPI document has a client method, except `listVocabulary`, which is listed with its reason. That list only shrinks.
