With no `Endpoint` configured, `S3ObjectStore` builds `https://s3.{Region}.amazonaws.com` (`src/Bytex.Persistence.S3/S3ObjectStore.cs:99` on main 3019939). The AWS China regions, `cn-north-1` and `cn-northwest-1`, are served under their own DNS suffix, `amazonaws.com.cn`. So a store configured for either region sends every request to a host that does not resolve.

**Expected**: `s3.cn-north-1.amazonaws.com.cn`, with the bucket in the host for virtual hosted style.
**Actual**: `s3.cn-north-1.amazonaws.com`.

## Test

Theory `The_default_endpoint_uses_the_dns_suffix_of_the_region` in `S3BoundaryTests` reads the address of the first request for four cases (one other region as a control). On main the three China cases fail:

```text
(region: "cn-north-1", bucket: "two.parts")
Expected: ···"n-north-1.amazonaws.com.cn/two.parts/test"
Actual:   ···"3.cn-north-1.amazonaws.com/two.parts/test"
(region: "cn-north-1", bucket: "one")
Expected: ···"//one.s3.cn-north-1.amazonaws.com.cn/test"
Actual:   ···"ps://one.s3.cn-north-1.amazonaws.com/test"
(region: "cn-northwest-1", bucket: "one")
Expected: ···"e.s3.cn-northwest-1.amazonaws.com.cn/test"
Actual:   ···"/one.s3.cn-northwest-1.amazonaws.com/test"
```
