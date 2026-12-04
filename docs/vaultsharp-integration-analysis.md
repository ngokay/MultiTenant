# Phân tích tích hợp HashiCorp Vault bằng VaultSharp

> Trạng thái: tài liệu phân tích ban đầu; implementation hiện đã được thêm trong `ETC.Database.Vault` và adapter Infrastructure. Các quyết định môi trường/auth ngoài token vẫn cần ops xác nhận.

## 1. Mục tiêu và phạm vi

Tách phần giao tiếp HashiCorp Vault khỏi API và hạ tầng tenant hiện tại bằng một class library riêng. Library sử dụng VaultSharp để đọc secret KV v2; API tiếp tục chọn nguồn cấu hình tenant qua `TenantDatabaseResolution:UseVault` và cấp cấu hình cho luồng cache Redis, tạo `NpgsqlDataSource` và EF Core hiện có.

Phạm vi secret trong thiết kế này là metadata kết nối PostgreSQL theo tenant, không phải toàn bộ cấu hình ứng dụng. Domain và Application không phụ thuộc VaultSharp. API không gọi Vault trực tiếp.

## 2. Hiện trạng trước khi triển khai

- `ETC.Database.Infrastructure` chứa `VaultTenantDatabaseRepository`, đăng ký là `ITenantDatabaseConfigurationProvider`.
- Trước thay đổi theo tài liệu này, provider dùng `IHttpClientService`, tự tạo URL KV v2, gắn `X-Vault-Token` và deserialize JSON trực tiếp.
- `TenantDatabaseResolutionService` chọn `Vault` hoặc `Database` khi service được khởi tạo. Cache key Redis có source, do đó dữ liệu từ Vault và Master catalog không đè lên nhau.
- Redis cache TTL mặc định là 2 phút; local `NpgsqlDataSource` validity mặc định là 1 phút. Khi cache bỏ lỡ hoặc Redis lỗi, resolver gọi provider nguồn đã chọn.
- Cấu hình Vault hiện nằm trong `DatabaseCore:Vault` (`Address`, `Token`, `KvMount`). `PathPrefix` được nhắc trong design notes nhưng chưa có trong `VaultConfigurationOptions`; provider hiện chỉ nối mount với tenant code.
- Implementation hiện tại thêm project `ETC.Database.Vault` và package VaultSharp 1.17.5.1; Infrastructure giữ provider adapter.
- Token `root` đã được gỡ khỏi `appsettings.json`; `UseVault` mặc định là `false` để demo local tiếp tục dùng Master catalog. Bật Vault yêu cầu inject token qua môi trường triển khai.

## 3. Kiến trúc đề xuất

Tạo project `src/ETC.Database.Vault/ETC.Database.Vault.csproj` (hoặc tên tương đương được thống nhất trong solution), target `net10.0`. Project này là adapter cho VaultSharp, không chứa logic HTTP của API, nghiệp vụ tenant hay truy cập PostgreSQL.

```text
ETC.Database.Api
  └─ ETC.Database.Infrastructure
       ├─ ITenantDatabaseConfigurationProvider (Application abstraction)
       ├─ VaultTenantDatabaseRepository (adapter nguồn tenant)
       ├─ RedisTenantDatabaseCache
       └─ TenantDataSourceCacheManager
            └─ ETC.Database.Vault (class library)
                 └─ VaultSharp client, KV v2 adapter, Vault options
```

### Trách nhiệm theo project

| Thành phần | Trách nhiệm |
|---|---|
| `ETC.Database.Domain` | Kiểu cấu hình tenant dùng chung như `TenantDatabaseConfiguration`; không tham chiếu VaultSharp. |
| `ETC.Database.Application` | Hợp đồng nguồn cấu hình `ITenantDatabaseConfigurationProvider` và resolution/cache flow; không biết API Vault. |
| `ETC.Database.Vault` | Tạo client VaultSharp, đọc KV v2 theo mount/path, deserialize generic theo `T`, đồng thời cung cấp configuration provider và refresh service cho application settings. |
| `ETC.Database.Infrastructure` | Adapter `VaultTenantDatabaseRepository` chuyển kết quả từ library sang `ITenantDatabaseConfigurationProvider`; điều phối Redis, fallback policy, version và pool. |
| `ETC.Database.Api` | Composition root: bind config, đăng ký services, chọn Vault hay Master catalog. Không chứa token trong code. |

Dependency direction: Infrastructure tham chiếu Vault library; API tham chiếu Infrastructure như hiện tại. Không tạo dependency ngược từ Vault library tới API/Infrastructure. Nếu library cần DTO, dùng DTO riêng trung lập ở library rồi map ở adapter, hoặc chuyển hợp đồng tối thiểu sang abstraction project phù hợp; tránh kéo cả Infrastructure vào Vault library.

## 4. Hợp đồng và dữ liệu secret

KV v2 được đọc theo cặp mount và secret path. Ví dụ mount `kv`, path `tenant-databases/TENANT_001` tương ứng secret `kv/tenant-databases/TENANT_001` trong Vault CLI/UI; VaultSharp phải gọi API KV v2 đúng mount/path, không tự ghép URL HTTP trong code ứng dụng.

Secret data đề xuất:

```json
{
  "tenantCode": "TENANT_001",
  "connectionString": "Host=...;Database=...;Username=...;Password=...;SSL Mode=Require",
  "version": 3,
  "isActive": true,
  "updatedAt": "2026-12-01T10:00:00Z"
}
```

- `connectionString`: bắt buộc; không log giá trị này.
- `version`: số nguyên dương, tăng đơn điệu mỗi khi thay đổi connection hoặc trạng thái active. Cần xác nhận chính sách này vì Vault KV v2 cũng có version metadata riêng; không nên ngầm dùng revision của Vault làm version cấu hình nếu rollback/restore được phép.
- `tenantCode`: khuyến nghị, phải khớp tenant đang tra cứu; nếu vắng mặt, adapter có thể gán code từ request như hiện tại.
- `isActive`: mặc định `true` nếu thiếu chỉ khi đó là chính sách tương thích đã chấp thuận; tốt hơn là quy định rõ trường bắt buộc để tránh secret cấu hình thiếu bị kích hoạt ngoài ý muốn.
- `updatedAt`: tùy chọn, chỉ dùng cho chẩn đoán; không dùng làm cơ chế version.

`PathPrefix` nên được bổ sung vào cấu hình nếu muốn phân cấp path hoặc tránh dùng tên tenant làm path trực tiếp. Quy tắc chuẩn hóa tenant code/path phải nhất quán với `TenantCodeNormalizer`; mã tenant không được phép tạo path traversal.

## 5. Luồng xử lý runtime

1. Middleware xác thực request và tenant code như hiện tại.
2. Resolver tra local pool cache; nếu hợp lệ thì mượn lease và không gọi Redis/Vault.
3. Khi local cache hết hạn, resolver tra Redis theo tenant và nguồn đã chọn.
4. Khi Redis miss/lỗi, single-flight theo tenant gọi `ITenantDatabaseConfigurationProvider` tương ứng.
5. Adapter Vault gọi class library; library dùng VaultSharp với KV v2 để đọc secret và trả DTO/configuration; adapter kiểm tra tenant/version rồi trả về resolver.
6. Resolver ghi cấu hình vào Redis, kiểm tra active/version và tạo hoặc xoay vòng `NpgsqlDataSource` theo cơ chế lease hiện có.
7. DbContext scoped của request dùng data source đã resolve; token Vault không truyền sang DbContext hay client response.

Redis đang lưu cả `TenantDatabaseConfiguration`, gồm connection string. Vì vậy chuyển sang Vault giảm việc lưu bí mật ở catalog nguồn nhưng **không** loại bỏ connection string khỏi Redis. Cần quyết định bảo vệ Redis bằng private networking, TLS, ACL, quyền tối thiểu và TTL phù hợp; hoặc đổi cache chỉ lưu dữ liệu ít nhạy cảm/secret reference nếu yêu cầu bảo mật bắt buộc.

## 6. DI và cấu hình

Class library nên cung cấp extension kiểu `AddVaultClient(...)` để đăng ký client/service và options, nhưng không tự đọc `IConfiguration` toàn cục. API/Infrastructure truyền section/configuration rõ ràng tại composition root. VaultSharp client nên đăng ký singleton nếu thư viện và cấu hình xác thực sử dụng cho phép; không tạo client mỗi lần đọc secret.

Cấu hình dự kiến:

```json
{
  "DatabaseCore": {
    "Vault": {
      "Address": "https://vault.example.internal",
      "KvMount": "kv",
      "PathPrefix": "tenant-databases",
      "Authentication": "Kubernetes"
    }
  },
  "TenantDatabaseResolution": {
    "UseVault": true
  }
}
```

Không đưa `Token`, AppRole Secret ID, client certificate key hoặc Kubernetes credential vào committed `appsettings*.json`. Với môi trường phát triển có thể dùng `dotnet user-secrets`; triển khai dùng workload identity phù hợp (Kubernetes auth, AppRole được bảo vệ, cloud identity hoặc auth method đã được vận hành phê duyệt). Nếu bắt buộc dùng token, cấp token ngắn hạn/renewable với policy chỉ đọc đúng path và inject qua secret store của nền tảng.

`UseVault` hiện được chụp tại thời điểm tạo resolver; thay đổi nguồn cần restart API. Tài liệu triển khai phải nêu rõ hành vi này hoặc thiết kế lại nếu yêu cầu đổi nguồn nóng.

## 7. Lỗi, retry và bảo mật

- Không log token, response body chứa secret, connection string hoặc exception message nếu có khả năng lộ payload nhạy cảm. Log tenant code, operation, Vault path đã được kiểm soát, status/error category và correlation ID.
- Phân biệt secret không tồn tại (tenant not found), lỗi xác thực/phân quyền, Vault unavailable/timeout, dữ liệu sai schema và tenant bị disable. Không biến lỗi auth hoặc dữ liệu hỏng thành “tenant not found”.
- Dùng cancellation token xuyên suốt. Retry chỉ với lỗi tạm thời (timeout/5xx/429) và backoff có jitter, giới hạn tổng thời gian; không retry 403/404 hoặc lỗi parse. Tránh nhân đôi retry nếu VaultSharp đã được cấu hình retry.
- Chỉ dùng HTTPS ngoài loopback development; xác minh TLS certificate, không tắt kiểm tra chứng thư.
- Dùng Vault policy chỉ `read` đúng KV v2 path cần thiết; không cấp `list`, `create`, `update`, `delete` nếu runtime không cần.
- Kiểm soát quyền truy cập Redis vì cache hiện chứa connection string. Không trả secret trong API, health response, log, metric label hay exception.
- Xác định hành vi khi Vault ngừng hoạt động: cấu hình Redis còn TTL có thể tiếp tục phục vụ; cache miss không nên fallback âm thầm sang Master DB khi `UseVault=true`, vì sẽ làm sai nguồn và có thể quay lại secret cũ.
- Đánh giá rotation: Vault secret thay đổi chỉ được thấy sau TTL/local validity hoặc invalidation hiện có. Cần phối hợp tăng `version`, xóa Redis key/publish invalidation, và để pool cũ drain qua lease trước khi dispose.

## 8. Lộ trình triển khai

1. Chốt tên project, auth method Vault cho từng môi trường, schema/path secret, chính sách `version`, retry và outage behavior.
2. Tạo `ETC.Database.Vault` class library; thêm VaultSharp qua Central Package Management trong `Directory.Packages.props`; giữ package chỉ trong library.
3. Cài đặt options/validation, factory hoặc DI extension, KV v2 reader và DTO trung lập. Không tự dựng request HTTP/JSON trong consumer.
4. Thay implementation giao tiếp HTTP hiện tại bằng VaultSharp trong adapter/repository; giữ nguyên `ITenantDatabaseConfigurationProvider` và pipeline resolver/cache/pool.
5. Bổ sung `PathPrefix` nếu được chốt; cập nhật `DatabaseCoreOptions`, binding, ValidateOnStart và sample cấu hình không bí mật.
6. Cập nhật solution project references và tài liệu vận hành: tạo policy/auth role, ghi secret, rotate token/credentials, cập nhật tenant version và invalidation.
7. Thêm kiểm thử cho KV v2 mapping, path escaping, missing secret, permission denied, timeout/cancellation, malformed fields, version conflict và không log secret; kiểm tra cả DI validation khi Vault được chọn và khi Master catalog được chọn.
8. Triển khai thử ở môi trường không production, xác nhận truy cập Vault/Redis/Postgres và rollback về nguồn Master theo quy trình vận hành; không tự fallback giữa nguồn trong cùng runtime.

## 9. Các quyết định cần được devlead/ops xác nhận

1. Vault auth method nào được phép ở local, staging và production?
2. Secret path chuẩn là `{mount}/{tenantCode}` hay `{mount}/{prefix}/{tenantCode}`?
3. `version` do hệ thống quản lý trong secret hay dùng metadata revision của KV v2? Rollback có được phép không?
4. Redis có được phép giữ connection string rõ trong thời gian TTL không?
5. Khi Vault mất kết nối, chấp nhận dùng cấu hình đã cache đến hết TTL hay cần fail closed ngay?
6. Tên project được đề xuất là `ETC.Database.Vault`; có cần publish thành NuGet nội bộ hay chỉ project reference trong solution?

## 10. Kết luận và trạng thái triển khai

Thiết kế đã được hiện thực hóa theo hướng class library `ETC.Database.Vault` sở hữu VaultSharp/KV v2, application configuration provider và refresh service; `ETC.Database.Infrastructure` giữ adapter tenant và pipeline Redis/cache/pool hiện có. Domain/Application không tham chiếu VaultSharp. Build solution Release đã thành công; cần xác nhận auth method production, token renewal, outage behavior và bảo vệ connection string trong Redis trước khi triển khai production.
