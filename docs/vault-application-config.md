# Nạp `DatabaseCore` từ Vault khi khởi động và refresh nóng

Class library `ETC.Database.Vault` đọc secret KV v2 tại `DatabaseCore:Vault:ConfigurationPath` trước khi khởi tạo host. Mặc định path là `DatabaseCore`, mount là `kv`; sau đó thư viện kiểm tra lại secret mỗi 30 giây. Nếu nội dung thay đổi và hợp lệ, cấu hình được reload mà không restart process.

## Bootstrap cần ở ngoài Vault

Ứng dụng không thể lấy địa chỉ Vault hoặc credential đầu tiên từ chính Vault. Các giá trị bootstrap sau phải được cấp từ environment/secret store của nền tảng:

- `DatabaseCore:Vault:Address`
- `DatabaseCore:Vault:Token`
- `DatabaseCore:Vault:KvMount` (mặc định `kv`)
- `DatabaseCore:Vault:ConfigurationPath` (mặc định `application/databasecore`)
- `DatabaseCore:Vault:ConfigurationRefreshIntervalSeconds` (mặc định 30)

Ví dụ PowerShell cho local/dev (không commit token):

```powershell
$env:DatabaseCore__Vault__Address = "http://localhost:8200"
$env:DatabaseCore__Vault__Token = "<token-co-policy-read-only>"
$env:DatabaseCore__Vault__LoadApplicationConfig = "true"
```

Trong production dùng HTTPS và auth identity/token có policy tối thiểu chỉ đọc `kv/data/application/databasecore`. Không dùng root token. Token bootstrap được giữ ngoài payload để tránh vòng phụ thuộc; đổi token bootstrap cần cập nhật secret store của nền tảng. Việc đổi các giá trị `DatabaseCore` khác trong secret không cần restart.

## Schema KV v2

Có hai dạng dữ liệu được hỗ trợ:

1. **Secret data chính là JSON `DatabaseCoreOptions`**: `CapacityWaitTimeout`, `CommandTimeoutSeconds`, ... là các field trực tiếp trong secret. Đây là dạng phù hợp với secret path `DatabaseCore` và JSON bạn mô tả.
2. **Secret data có field `DatabaseCore`**: field đó chứa object JSON hoặc chuỗi JSON.

Ví dụ dạng thứ nhất (các field trực tiếp trong secret data):

```json
{
  "RedisConnectionString": "<redis connection string>",
  "RedisKeyPrefix": "etc:tenant:database",
  "MasterConnectionString": "<master postgres connection string>",
  "MaximumDataSources": 100,
  "MaximumPoolSize": 30,
  "MinimumPoolSize": 0,
  "ConnectionTimeoutSeconds": 15,
  "CommandTimeoutSeconds": 30,
  "IdleTimeout": "00:10:00",
  "EvictionInterval": "00:01:00",
  "CapacityWaitTimeout": "00:00:05",
  "HealthCheckInterval": "00:01:00",
  "HealthCheckConcurrency": 10,
  "RedisConnectTimeoutMilliseconds": 3000
}
```

Không cần đưa `DatabaseCore.Vault` vào payload. Nếu payload có object đó, API không áp dụng nó; Vault bootstrap luôn lấy từ cấu hình triển khai bên ngoài. `TenantDatabaseResolution` cũng không nằm trong payload này, nên lựa chọn nguồn tenant hiện tại (`UseVault` hoặc Master catalog) và logic tenant không thay đổi.

Ghi secret bằng Vault CLI (file JSON giữ kiểu boolean/number/object thay vì biến chúng thành chuỗi):

```powershell
vault kv put -mount=kv DatabaseCore @databasecore.json
```

Đảm bảo token ghi secret có quyền `create`/`update`; token runtime chỉ cần quyền `read`. CLI hỗ trợ ghi dữ liệu từ file JSON theo cách trên. [HashiCorp `kv put`](https://developer.hashicorp.com/vault/docs/commands/kv/put), [KV v2 write guidance](https://developer.hashicorp.com/vault/docs/secrets/kv/kv-v2/cookbook/write-data).

## Giá trị nào cập nhật nóng

- Thay đổi Redis connection string/timeout tạo multiplexer mới; các thao tác Redis đang dùng multiplexer cũ được để hoàn thành rồi mới đóng kết nối cũ.
- Thay đổi Master connection string/timeout tạo `NpgsqlDataSource` mới; truy vấn đang chạy trên data source cũ được để hoàn tất.
- Thay đổi pool sizes/connection timeout làm tenant pool cũ được retire và pool mới được tạo khi tenant được resolve tiếp theo. Lease hiện tại tiếp tục chạy đến khi release.
- Prefix Redis, idle timeout, capacity wait, concurrency và lịch health/eviction được đọc qua options monitor ở lần sử dụng/chu kỳ kế tiếp.
- Nếu Vault không khả dụng khi khởi động, API fail startup. Nếu Vault tạm mất sau khi đã chạy, API giữ cấu hình hợp lệ gần nhất và log lỗi không kèm response body/secret; lần polling sau sẽ thử lại.

Thay đổi không hợp lệ bị bỏ qua, cấu hình hợp lệ gần nhất tiếp tục hoạt động. `UseVault` không được đọc từ secret này và không đổi khi refresh; vì resolver hiện chụp nguồn tenant lúc khởi tạo, muốn chuyển tenant source vẫn cần restart.
