# Task breakdown: tích hợp VaultSharp qua class library

Tài liệu phân chia công việc để nhiều member triển khai độc lập, hạn chế sửa cùng file. Phạm vi bám theo thiết kế tại [vaultsharp-integration-analysis.md](vaultsharp-integration-analysis.md).

## Quy ước phối hợp

- Thống nhất trước contract secret và quyết định đang mở ở mục 10 của tài liệu phân tích: auth method, mount/path, ý nghĩa `version`, outage behavior và cách bảo vệ Redis.
- Mỗi member làm trong branch riêng; không tự sửa file thuộc workstream khác. Nếu cần đổi contract hoặc file dùng chung, tạo đề xuất ngắn và đợi người điều phối chốt.
- Member A là integration owner: duy trì sơ đồ dependency, ghép branch theo thứ tự bên dưới, giải quyết conflict và chịu trách nhiệm source build cuối.
- Các tên file/project bên dưới là dự kiến; người điều phối chốt tên một lần trước khi bắt đầu để tránh tạo hai project/contract khác nhau.

## Phân công song song

| Owner | Workstream | Phạm vi sở hữu chính | Không sửa |
|---|---|---|---|
| Member A — Integration owner | Contract, DI và tích hợp resolver | `ETC.Database.Infrastructure/DependencyInjection/DatabaseCoreServiceCollectionExtensions.cs`, registration/adapter wiring và project reference solution khi ghép | Vault client internals; test của Member D |
| Member B — Vault library | Class library `ETC.Database.Vault` mới; VaultSharp client, options, KV v2 read abstraction/DTO và DI extension | `ETC.Database.Infrastructure`, `Directory.Packages.props`, API appsettings |
| Member C — Infrastructure adapter/configuration | `VaultTenantDatabaseRepository`, `DatabaseCoreOptions`, cấu hình binding/validation và cấu hình mẫu an toàn | Project VaultSharp internals; test project |
| Member D — Quality/operations | Kiểm thử provider/resolver behavior; tài liệu vận hành, policy/path/secret setup, rotation/runbook | Source implementation production; package/project wiring |

### Member A — Contract và tích hợp composition root

**Mục tiêu:** giữ nguyên hợp đồng `ITenantDatabaseConfigurationProvider` và pipeline resolver hiện có, đăng ký đúng adapter/library, không đưa VaultSharp vào API/Application.

**Việc cần làm:**

1. Chốt cùng B và C contract tối thiểu của Vault library: interface gọi đọc secret, kiểu kết quả trung lập, exception/error categories, cancellation token và options.
2. Thêm project reference cần thiết vào Infrastructure và solution; phối hợp B để tránh sửa trùng solution file.
3. Cập nhật DI ở `DatabaseCoreServiceCollectionExtensions` để đăng ký Vault library và adapter đúng lifetime; không tạo client mới theo mỗi request.
4. Giữ selection `UseVault`/Master catalog và behavior Redis/pool như hiện tại; không thêm fallback ngầm giữa hai nguồn.
5. Review dependency graph: Application/Domain không được tham chiếu VaultSharp hoặc project Vault.

**Đầu ra:** DI chạy được với cả `UseVault=true` và `false`; project graph đúng chiều; ghi lại registration/lifetime đã chọn.

**Điều kiện nhận việc:** B và C cung cấp contract/options được thống nhất. Có thể chuẩn bị DI skeleton sau khi chốt tên extension và interface.

### Member B — Class library VaultSharp

**Mục tiêu:** tạo adapter thư viện độc lập, chịu trách nhiệm duy nhất cho client VaultSharp và thao tác KV v2.

**Việc cần làm:**

1. Tạo `src/ETC.Database.Vault/ETC.Database.Vault.csproj`, target cùng framework chính của solution.
2. Khai báo phiên bản VaultSharp theo Central Package Management trong `Directory.Packages.props`; package reference chỉ đặt trong project Vault library.
3. Thiết kế options và validation cho Vault address, auth method/credentials, mount, path prefix, timeout/retry theo quyết định đã chốt.
4. Cài đặt client/service đọc KV v2; nhận secret path tách biệt với mount, truyền cancellation token, map data sang DTO trung lập.
5. Hạn chế public API của library; không tham chiếu ASP.NET API, Infrastructure, EF Core, Npgsql hoặc Redis.
6. Không log token, secret payload hay connection string. Không tự implement HTTP request/JSON wire format nếu VaultSharp API đáp ứng chức năng.

**Đầu ra:** class library build độc lập, public registration/client contract và mô tả auth configuration; không chứa token/secret trong cấu hình mẫu.

**Không thuộc phạm vi:** chọn tenant source, Redis cache, tạo connection pool, ánh xạ domain/application entity.

### Member C — Adapter và cấu hình Infrastructure

**Mục tiêu:** thay giao tiếp Vault HTTP trực tiếp hiện nay bằng client từ class library, giữ nguyên hợp đồng nguồn cấu hình tenant.

**Việc cần làm:**

1. Chuyển `VaultTenantDatabaseRepository` sang gọi contract của project Vault; bỏ logic dựng URL, header `X-Vault-Token` và deserialize response Vault trực tiếp tại Infrastructure.
2. Map DTO Vault sang `TenantDatabaseConfiguration`; kiểm tra tenant code, connection string và positive monotonic `version` theo contract.
3. Bổ sung `PathPrefix`/các option đã được chốt vào cấu hình Infrastructure và startup validation; đồng bộ options với Member B.
4. Giữ `ITenantDatabaseConfigurationProvider`, `TenantConfigurationSource.Vault` và pipeline resolver/cache/pool ổn định.
5. Xóa dependency/registration `IHttpClientService` dành riêng cho Vault nếu không còn consumer; trước khi xóa, kiểm tra usages khác và không xóa service dùng chung.
6. Đảm bảo cấu hình mẫu không có token thật hoặc giá trị `root`; dùng environment variable/user-secrets placeholder không nhạy cảm.

**Đầu ra:** Infrastructure dùng Vault library, lỗi được phân loại theo contract, không ghi dữ liệu bí mật vào log.

**Không thuộc phạm vi:** sửa Vault client internals hoặc thay chính sách cache/version mà chưa được chốt.

### Member D — Kiểm thử và vận hành

**Mục tiêu:** xác nhận behavior hợp đồng, các nhánh lỗi và hướng dẫn vận hành mà không sửa implementation production.

**Việc cần làm:**

1. Bổ sung test cho Vault adapter/provider bằng fake/mock client: secret hợp lệ, missing secret, sai tenant, thiếu connection string/version, inactive tenant, cancellation và lỗi Vault auth/timeout.
2. Thêm test serialization/mapping nếu mapping nằm ở library; không cần kết nối Vault thật trong test tự động.
3. Kiểm tra resolver giữ đúng nguồn đã chọn, cache key tách source và không fallback sang Master khi Vault lỗi.
4. Viết runbook: tạo KV v2 secret, policy read-only đúng path, auth role/identity theo môi trường, inject credential, rotate credential/version, invalidate Redis và theo dõi pool drain.
5. Nêu rõ Redis hiện giữ connection string trong TTL và đề xuất kiểm soát ACL/TLS/network access theo quyết định đã chốt.

**Đầu ra:** test cô lập, runbook có lệnh/mẫu không chứa credential thật, danh sách xác nhận thủ công staging.

**Không thuộc phạm vi:** thay đổi source implementation hoặc giả định auth method chưa được chốt.

## Thứ tự ghép và dependency

```text
Chốt contract + quyết định vận hành
             |
       +-----+------+
       |            |
   Member B      Member D
   Vault library test scaffolding/runbook draft
       |
   Member C (adapter/config)
       |
   Member A (DI/solution integration)
       |
 Member D hoàn tất test trên contract đã ghép
       |
 Integration owner review và build toàn solution
```

- B và D có thể khởi động song song sau khi contract được chốt; D viết test dựa trên interface giả/fake nếu library chưa sẵn.
- C cần contract của B trước khi hoàn thiện adapter; trong lúc chờ có thể chuẩn bị mapping và danh sách option nhưng không tự định nghĩa public API thứ hai.
- A có thể chuẩn bị thay đổi DI sau khi tên project/extension được B thống nhất; ghép DI sau khi B và C đã có commit để hạn chế conflict.
- Chỉ A sửa `DatabaseCoreServiceCollectionExtensions.cs` và solution file trong giai đoạn tích hợp. B sở hữu project Vault mới và package version; C sở hữu provider/options; D sở hữu test/docs.
- Nếu cần chỉnh `Directory.Packages.props`, B là người sửa duy nhất và báo phiên bản package trước khi merge.

## Tiêu chí hoàn tất chung

- VaultSharp chỉ được tham chiếu trong class library Vault; API không gọi Vault trực tiếp, Domain/Application không phụ thuộc VaultSharp.
- Tenant provider trả đúng cấu hình KV v2; không log token, secret payload hoặc connection string.
- `UseVault=true` gọi Vault làm nguồn khi cache miss; lỗi Vault không âm thầm chuyển sang Master catalog. `UseVault=false` tiếp tục dùng Master catalog.
- Redis TTL, local data source validity, version rotation và lease/drain behavior vẫn hoạt động theo thiết kế hiện tại.
- Thiếu/sai config được phát hiện lúc startup khi source tương ứng được chọn; cấu hình mẫu không có credential thật.
- Test không cần Vault instance; các bước kiểm tra staging được ghi rõ trong runbook.
- Integration owner ghép thay đổi và xác nhận build solution sau khi các workstream hoàn thành.

## Các điểm chưa thể giao tự quyết

Devlead/ops cần chốt trước khi implementation dựa vào chúng:

1. Auth method theo môi trường.
2. Secret path và `PathPrefix`.
3. `version` là field do ứng dụng quản lý hay Vault KV revision; cách xử lý rollback.
4. Có chấp nhận Redis giữ connection string đến TTL hết hạn không.
5. Outage behavior khi Vault không khả dụng và cache miss.
6. Class library chỉ là project nội bộ hay cần đóng gói NuGet riêng.

Nếu quyết định nào chưa có, member ghi assumption trong PR; không triển khai fallback hoặc thay đổi schema bí mật một cách ngầm định.
