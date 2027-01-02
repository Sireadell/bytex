`SigV4` builds the signed `host` header from `uri.Host` (`src/Bytex.Persistence.S3/SigV4.cs:66` on main 3019939). For an endpoint with a non-ASCII name, such as `https://bücher.example`, `uri.Host` is the Unicode form. `HttpClient` sends the punycode form, `xn--bcher-kva.example`, in the `Host` header.

So the store signs one host and sends another. Any S3-compatible server that checks the signature recomputes it over the host it received and rejects every request with `SignatureDoesNotMatch`.

**Expected**: the request to `https://bücher.example` is signed exactly as the request to `https://xn--bcher-kva.example`, since that is what goes on the wire.
**Actual**: the two signatures differ.

## Test

`An_international_endpoint_is_signed_under_the_host_name_that_is_sent` in `SigV4HostTests` signs the same request for both spellings of the host with fixed credentials and a fixed time. On main:

```text
Assert.Equal() Failure: Strings differ
Expected: ..."amz-date, Signature=d8449f68e2bd505d86aeb"...
Actual:   ..."amz-date, Signature=95b6df9dacff23d0c5bf9"...
```

`Uri.IdnHost` gives the name that is sent.
