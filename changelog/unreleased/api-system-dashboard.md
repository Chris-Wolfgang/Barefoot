type: feature

Add `GET /system/dashboard` for the Admin's landing page. It answers the last run that is over, the digests sent and failed this calendar month (UTC), the worker last seen, how many people have signed in, how many own an active search, and how many searches are active. It also lists what needs attention: a last run that did not finish, digests that could not be delivered this month, and airports without a time zone. The budget figures from the hosting platform are not read yet, so they are all unknown.
