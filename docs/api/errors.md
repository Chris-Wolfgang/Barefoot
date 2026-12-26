# Error codes

Generated from the `ErrorCode` fields of `Wolfgang.Barefoot.Core` by `ErrorCodes.ToMarkdown()`. Do not
edit this file by hand; change the code and run `scripts/Update-GeneratedDocs.ps1`. A test fails when the
two differ.

Every error the API answers with is `application/problem+json` (ADR 0012). Its `type` points at the
row of its code here; its `code`, `status` and `severity` are the first three columns; and its `detail`
is the message with the placeholders filled in. The codes are grouped by the class that declares them.

## CatalogErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="catalog-snapshot_refused"></a>`catalog.snapshot_refused` | 422 | error | {0} |

## DatabaseErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="database-missing_migration"></a>`database.missing_migration` | 503 | error | Missing migration: {0}. Run `bf-maint migrate`. |
| <a id="database-newer_schema"></a>`database.newer_schema` | 503 | error | The database is newer than this build. Deploy the matching API version. |
| <a id="database-quota_exhausted"></a>`database.quota_exhausted` | 503 | error | The database's free allowance for this month is used up. It resets at {0}. |
| <a id="database-unavailable"></a>`database.unavailable` | 503 | error | The database cannot be reached. |
| <a id="database-waking"></a>`database.waking` | 503 | warning | Warming up. Please wait… |

## DigestErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="digest-not_found"></a>`digest.not_found` | 404 | error | There is no digest {0}. |

## GeneralErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="auth-forbidden"></a>`auth.forbidden` | 403 | warning | You are not allowed to do that. |
| <a id="auth-not_signed_in"></a>`auth.not_signed_in` | 401 | warning | Sign in to continue. |
| <a id="internal-error"></a>`internal.error` | 500 | error | Something went wrong on our side. Quote the trace id {0} when you report it. |
| <a id="request-malformed"></a>`request.malformed` | 400 | warning | The request could not be read. Check what was sent. |
| <a id="request-method_not_allowed"></a>`request.method_not_allowed` | 405 | warning | This address does not take that method. |
| <a id="request-no_such_route"></a>`request.no_such_route` | 404 | warning | There is nothing at this address. |
| <a id="request-not_acceptable"></a>`request.not_acceptable` | 406 | warning | This address cannot answer in a format the request accepts. |
| <a id="request-too_large"></a>`request.too_large` | 413 | warning | The request is too large. |
| <a id="request-unsupported_media_type"></a>`request.unsupported_media_type` | 415 | warning | This address does not take a body of that content type. |

## IssueErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="issue-not_found"></a>`issue.not_found` | 404 | error | There is no open issue {0}. |
| <a id="issue-note_too_long"></a>`issue.note_too_long` | 422 | warning | A note is at most {0} characters. |
| <a id="issue-resolves_itself"></a>`issue.resolves_itself` | 409 | warning | Issue {0} clears on its own, so it cannot be resolved by hand. {1} |

## PageErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="page-malformed"></a>`page.malformed` | 400 | error | The page that was asked for is not valid. Check the cursor, the sort and the size. |

## PreconditionErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="precondition-failed"></a>`precondition.failed` | 412 | warning | It was changed since you read it. Reload it and try again. |
| <a id="precondition-required"></a>`precondition.required` | 428 | warning | Say which version you are changing: send If-Match with the ETag you read. |

## PriceHistoryErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="price_history-resort_not_searched"></a>`price_history.resort_not_searched` | 404 | error | Search {0} does not look at resort {1}. |

## RecipientErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="recipient-address_invalid"></a>`recipient.address_invalid` | 422 | warning | '{0}' is not an e-mail address. |
| <a id="recipient-address_required"></a>`recipient.address_required` | 422 | warning | Give the recipient an e-mail address. |
| <a id="recipient-address_taken"></a>`recipient.address_taken` | 409 | warning | You already have a recipient with the address {0}. |
| <a id="recipient-address_too_long"></a>`recipient.address_too_long` | 422 | warning | An e-mail address is at most {0} characters. |
| <a id="recipient-limit_reached"></a>`recipient.limit_reached` | 422 | warning | An address book holds at most {0} recipients. |
| <a id="recipient-name_required"></a>`recipient.name_required` | 422 | warning | Give the recipient a name. |
| <a id="recipient-name_too_long"></a>`recipient.name_too_long` | 422 | warning | A name is at most {0} characters. |
| <a id="recipient-not_found"></a>`recipient.not_found` | 404 | error | There is no recipient {0} in this address book. |
| <a id="recipient-own_address"></a>`recipient.own_address` | 422 | warning | That is the address you sign in with. Your digests already go to it. |

## ReferenceErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="airport-not_found"></a>`airport.not_found` | 404 | error | There is no airport {0}. |
| <a id="airport-time_zone_required"></a>`airport.time_zone_required` | 422 | warning | Give the airport a time zone. |
| <a id="airport-time_zone_unknown"></a>`airport.time_zone_unknown` | 422 | warning | '{0}' is not a time zone. Use an IANA name such as 'America/St_Vincent'. |
| <a id="resort-drive_minutes_negative"></a>`resort.drive_minutes_negative` | 422 | warning | The drive time cannot be less than zero minutes. |
| <a id="resort-not_found"></a>`resort.not_found` | 404 | error | There is no resort {0}. |
| <a id="resort-short_name_required"></a>`resort.short_name_required` | 422 | warning | Give the resort a short name. |
| <a id="resort-short_name_too_long"></a>`resort.short_name_too_long` | 422 | warning | A short name is at most {0} characters. |

## ResultErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="result-flight_set_not_found"></a>`result.flight_set_not_found` | 404 | error | There is no flight set {0}. |

## RunErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="run-attempt_superseded"></a>`run.attempt_superseded` | 409 | error | The attempt is no longer the current one. The result was not stored. |
| <a id="run-in_progress"></a>`run.in_progress` | 409 | error | A worker is working on a run at this moment. Start a new run when it has finished. |
| <a id="run-not_found"></a>`run.not_found` | 404 | error | There is no run {0}. |
| <a id="run-not_in_progress"></a>`run.not_in_progress` | 409 | error | The run {0} is not in progress. |
| <a id="run-nothing_to_resume"></a>`run.nothing_to_resume` | 404 | error | There is no unfinished run to resume. |
| <a id="run-result_conflict"></a>`run.result_conflict` | 422 | error | A different result is already stored for this attempt. |
| <a id="run-result_invalid"></a>`run.result_invalid` | 422 | error | A result says exactly one of: what was found, an error, or that the site does not offer it. |
| <a id="run-search_not_found"></a>`run.search_not_found` | 404 | error | There is no search {0} in the run {1}. |
| <a id="run-search_not_settled"></a>`run.search_not_settled` | 409 | error | The search {0} still has {1} lookups waiting. Its digest is made once each has a result or an error. |
| <a id="run-work_not_found"></a>`run.work_not_found` | 404 | error | There is no lookup {0} in the run {1}. |

## SearchErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="search-adults_not_positive"></a>`search.adults_not_positive` | 422 | warning | A search needs at least 1 adult; {0} was given. |
| <a id="search-airports_required"></a>`search.airports_required` | 422 | warning | Choose at least one departure airport, or turn flights off. |
| <a id="search-brand_unknown"></a>`search.brand_unknown` | 422 | warning | '{0}' is not a brand. |
| <a id="search-cabin_required"></a>`search.cabin_required` | 422 | warning | Choose a cabin, or turn flights off. |
| <a id="search-cabin_unknown"></a>`search.cabin_unknown` | 422 | warning | '{0}' is not a cabin. |
| <a id="search-children_need_beaches"></a>`search.children_need_beaches` | 422 | warning | {0} resorts are adults-only. Children and infants can travel only on a Beaches search. |
| <a id="search-filter_value_repeated"></a>`search.filter_value_repeated` | 422 | warning | A value can be chosen once per filter; {0} is chosen more than once. |
| <a id="search-flight_field_without_flights"></a>`search.flight_field_without_flights` | 422 | warning | This applies to flights, and the search does not include flights. |
| <a id="search-limit_not_positive"></a>`search.limit_not_positive` | 422 | warning | This limit must be greater than 0; {0} was given. |
| <a id="search-max_stops_negative"></a>`search.max_stops_negative` | 422 | warning | The most stops cannot be below 0; {0} was given. |
| <a id="search-name_required"></a>`search.name_required` | 422 | warning | Give the search a name. |
| <a id="search-name_too_long"></a>`search.name_too_long` | 422 | warning | A search name is at most {0} characters. |
| <a id="search-nights_not_positive"></a>`search.nights_not_positive` | 422 | warning | A stay is at least 1 night; {0} was given. |
| <a id="search-nights_too_many"></a>`search.nights_too_many` | 422 | warning | A stay is at most {0} nights; {1} was given. |
| <a id="search-recipient_repeated"></a>`search.recipient_repeated` | 422 | warning | A recipient can be chosen once per search; {0} is chosen more than once. |
| <a id="search-resorts_required"></a>`search.resorts_required` | 422 | warning | Choose at least one resort. |
| <a id="search-run_order_out_of_range"></a>`search.run_order_out_of_range` | 422 | warning | The run order is between {1} and {2}; {0} was given. |
| <a id="search-travellers_negative"></a>`search.travellers_negative` | 422 | warning | A number of travellers cannot be below 0; {0} was given. |
| <a id="search-travellers_too_many"></a>`search.travellers_too_many` | 422 | warning | A number of travellers is at most {0}; {1} was given. |
| <a id="search-window_dates_reversed"></a>`search.window_dates_reversed` | 422 | warning | The last check-in date, {1:yyyy-MM-dd}, is before the first, {0:yyyy-MM-dd}. |
| <a id="search-window_day_invalid"></a>`search.window_day_invalid` | 422 | warning | There is no day {1} in month {0}. |
| <a id="search-window_incomplete"></a>`search.window_incomplete` | 422 | warning | The check-in window is missing a value. |
| <a id="search-window_kind_unknown"></a>`search.window_kind_unknown` | 422 | warning | '{0}' is not a kind of check-in window. |
| <a id="search-window_mode_mixed"></a>`search.window_mode_mixed` | 422 | warning | A check-in window is either recurring or one-time. This value belongs to the other kind. |
| <a id="search-window_too_far_ahead"></a>`search.window_too_far_ahead` | 422 | warning | A check-in date is at most {1} years ahead; the last one, {0:yyyy-MM-dd}, is after {2:yyyy-MM-dd}. |
| <a id="search-window_too_long"></a>`search.window_too_long` | 422 | warning | A check-in window covers at most {0} days; this one covers {1}. |

## SearchStateErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="search-active_limit_reached"></a>`search.active_limit_reached` | 422 | warning | An owner may have at most {0} active searches; deactivate one first. |
| <a id="search-choice_unknown"></a>`search.choice_unknown` | 422 | warning | {0} names {1}, which cannot be chosen. |
| <a id="search-name_taken"></a>`search.name_taken` | 409 | warning | You already have a search named '{0}'. |
| <a id="search-not_deletable"></a>`search.not_deletable` | 409 | warning | Search {0} cannot be deleted: only a Draft that has never run can be. Deactivate it instead. |
| <a id="search-not_found"></a>`search.not_found` | 404 | error | There is no search {0}. |
| <a id="search-owner_cannot_own"></a>`search.owner_cannot_own` | 422 | warning | A search can be made for {0} once they have accepted the terms of use. |
| <a id="search-status_conflict"></a>`search.status_conflict` | 409 | warning | Search {0} is {1}, so it cannot be {2}. |

## SettingErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="setting-not_found"></a>`setting.not_found` | 404 | warning | There is no setting called '{0}'. |
| <a id="setting-value_invalid"></a>`setting.value_invalid` | 422 | warning | The value of {0} is refused. {1} |

## UserErrors

| Code | Status | Severity | Message |
|---|---|---|---|
| <a id="user-adults_not_positive"></a>`user.adults_not_positive` | 422 | warning | A party has at least 1 adult. |
| <a id="user-not_found"></a>`user.not_found` | 404 | error | There is no person {0}. |
| <a id="user-terms_version_not_current"></a>`user.terms_version_not_current` | 422 | warning | Version {0} of the terms is not the one in force. Reload the page and read version {1}. |
| <a id="user-time_zone_unknown"></a>`user.time_zone_unknown` | 422 | warning | '{0}' is not a time zone the application knows. |
| <a id="user-young_travellers_negative"></a>`user.young_travellers_negative` | 422 | warning | The number of children and of infants cannot be below 0. |
