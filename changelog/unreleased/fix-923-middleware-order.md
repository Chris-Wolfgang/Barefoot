type: fix

Behind the ingress, a sign-in redirect now uses https and every sign-in challenge carries the security headers, because sign-in runs after the forwarded headers and the security headers.
