# Android 正式版构建

正式 APK 与 smoke/emulator 产物完全分离。正式构建只允许通过 `Tools/Android/build_release_apk.ps1`，该入口会先执行 Unity Clean ARM64 签名构建，再执行独立 APK 静态审计。它不会上传 Site。

## 本机 Android 测试安装

共享测试机只安装 `com.personal.universalgacha.qa`。原应用 `com.personal.universalgacha` 及其数据保持原位。两套安装各用自己的证书、版本码和数据目录。不要把 QA 包外发，也不要用发行密钥签开发包。Java 类名仍沿用原命名空间。

以下命令在 Basic 根目录下执行。先检查工作室资源、双盘余量及当前工单的批准范围。使用本游戏的 `resources run`，签名作业登记 `--resource interface:gacha-signing`。本机凭据由当前 Windows 用户管理，使用 PowerShell 7。只在首次获准建立身份时运行一次 `qa_signing.ps1 -Mode Initialize`。保存返回的公开证书指纹用于后续比对。口令和版本记录由 Windows 当前用户保护，与密钥同存于 D 盘仓外的本游戏专用目录。更换账户或迁移机器前先核实恢复能力。缺件、指纹不符或无法读取时保留现场，禁止重新初始化。

1. 用 `-Mode Inspect` 核实当前测试证书和已签版本。新输入使用更高的整数版本码。相同版本码仅允许完全相同的已对齐输入重试。
2. Unity 开发构建的原始 APK 仅供中间处理。以下示例在受管作业内运行，输入为已核实的本游戏开发包及其 SHA-256。使用独立核验的 QA 指纹，勿从待装 APK 反向填写。输出须为当前轮次的新文件。

```powershell
$tools = '001_Games/universal-gacha-simulator/Tools/Android'
$unsigned = Join-Path $env:STUDIO_OUTPUT_DIR 'qa-aligned.apk'
$signed = Join-Path $env:STUDIO_OUTPUT_DIR 'qa.apk'
python -B "$tools/prepare_qa_apk.py" --input $sourceApk --sha256 $sourceHash `
    --output $unsigned --version-code $code --build-tools $buildTools
if ($LASTEXITCODE -ne 0) { throw 'QA package preparation failed' }
& "$tools/qa_signing.ps1" -Mode Sign -InputApk $unsigned -OutputApk $signed `
    -ExpectedCertificateSha256 $pin -MinimumVersionCode $code
& "$tools/qa_signing.ps1" -Mode Verify -InputApk $signed `
    -ExpectedCertificateSha256 $pin -MinimumVersionCode $code
```

3. 设备任务按本游戏规则另领共享设备和构建资源。已有签名包用 `run_emulator_preflight.ps1 -SkipBuild -QaApkPath <签名包>` 或 `install_smoke_content.ps1 -ApkPath <签名包>`。两者同时传入 `-ExpectedCertificateSha256 <公开指纹> -QaVersionCode <精确版本>`，保留各自原有的序列号、隔离、内容及证据要求。复用已安装包时仍须提供同一签名 APK 做比对。直接构建并预检时还需取得 Unity 和签名资源。
4. 覆盖更新仅针对 QA 安装。在真实退出复验中，沿用批准的离线合成数据流程，不使用通用内容安装脚本清空或重新写入已有资料。正式版升级、冷启和真实存档留存单独验收。

## 首次准备发行密钥

1. 在 Git 忽略的 `LocalContent/ReleaseSigning/` 下创建专用 keystore，或使用仓库外的私有路径。不得放入 `Assets/`、Git、APK、日志或公开配置。
2. 使用 JDK `keytool -genkeypair` 交互式创建密钥，不要把密码写进命令行、脚本或配置文件。
3. 至少制作两份加密离线备份，并记录保管位置。首次 stable 上传前必须由用户确认主副本和备份位置；丢失密钥会阻断覆盖升级。
4. 用 `apksigner verify --print-certs` 取得证书 SHA-256 指纹，将指纹保存在同一私有目录。每次正式审计必须显式传入预期指纹。

不要复用 Android debug keystore。Unity 在未启用 custom keystore 时会以调试密钥签名，该产物只能用于本地测试。

## 构建

在项目根目录执行：

```powershell
& Tools/Android/build_release_apk.ps1 `
  -VersionName 0.1.1 `
  -VersionCode 2 `
  -KeystorePath LocalContent/ReleaseSigning/universal-gacha-release.jks `
  -KeyAlias universal-gacha `
  -ExpectedCertificateSha256 <64位证书SHA-256>
```

脚本会安全提示输入 keystore 与 alias 密码；也可由 CI 临时注入 `TCG_ANDROID_KEYSTORE_PASSWORD` 和 `TCG_ANDROID_KEY_PASSWORD`。不要把这些变量永久写入用户或系统环境。

输出位于 `Builds/Android/Release/`：

- `UniversalGachaSimulator-release-<versionName>+<versionCode>.apk`
- 同名 `.release-audit.json`
- Unity 构建日志

构建入口会直接读取固定公网 `latest.json`，构建器在内存中设置版本、ARM64、APK 模式和 custom keystore，并在 `finally` 恢复原设置，因此不会要求把密码写入 `ProjectSettings.asset`。versionCode 必须严格高于公网当前 latest；无法读取或验证公网清单时正式构建关闭。

## 静态审计门槛

`Tools/Android/audit_release_apk.ps1` 必须全部通过：

- 包名、versionName、versionCode 与期望一致，versionCode 高于现有 stable。
- 只有 `arm64-v8a`，target SDK 至少 34，权限不越界。
- Manifest 未声明 `debuggable=true`。
- 无 Development/Profiler/Debugger/测试程序集标记。
- 签名有效、恰好一个 signer，且证书 SHA-256 与预期指纹完全一致。
- zipalign 通过，APK 内没有私有凭据、keystore 或本机内容路径。

审计通过只代表“本地正式候选”成立，不代表可发布。仍需完成干净安装、首次启动、Safe Area、内容下载和覆盖升级验收；P0-C Site stable gate 完成前也不得上传。
