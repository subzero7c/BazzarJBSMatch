# JBSMatch 签名文件清单

安装器会从 `signing-secrets/` 目录读取签名密钥；也可以用对应的环境变量提供。
`signing-secrets/` 已经被 `.gitignore` 忽略，目录里的文件不要提交，需要你单独安全保存和备份。

## 更新器签名需要保存的文件

| 文件 | 对应环境变量 | 是否需要备份 | 说明 |
| --- | --- | --- | --- |
| `signing-secrets/tauri-updater.key` | `TAURI_SIGNING_PRIVATE_KEY` | 需要 | Tauri 更新器私钥。丢失后，已有客户端可能无法验证之后发布的新更新。 |
| `signing-secrets/tauri-updater.password` | `TAURI_SIGNING_PRIVATE_KEY_PASSWORD` | 如果使用则需要 | 更新器私钥密码。如果私钥没有密码，可以不放这个文件。 |

更新器公钥不是秘密，位置在 `src-tauri/tauri.conf.json` 的 `plugins.updater.pubkey`。

## macOS 签名和公证需要保存的文件

| 文件 | 对应环境变量 | 是否需要备份 | 说明 |
| --- | --- | --- | --- |
| `signing-secrets/apple-signing-identity` | `APPLE_SIGNING_IDENTITY` | 需要 | Developer ID Application 证书身份名称。证书和私钥本体通常在 macOS 钥匙串里，也需要单独安全导出备份。 |
| `signing-secrets/apple-api-issuer` | `APPLE_API_ISSUER` | 需要 | Apple App Store Connect issuer ID，用于公证。 |
| `signing-secrets/apple-api-key` | `APPLE_API_KEY` | 需要 | Apple API key ID。 |
| `signing-secrets/apple-api-key-path` | `APPLE_API_KEY_PATH` | 需要 | Apple API 私钥文件路径。 |
| `signing-secrets/AuthKey_<APPLE_API_KEY>.p8` | 可由 `build.sh` 自动推断 | 需要 | Apple API 私钥文件。如果文件名和 `APPLE_API_KEY` 匹配，构建脚本可以自动推断路径。 |

## 不属于签名秘密的文件

下面这些不需要按“签名密钥”单独备份：

- `src-tauri/tauri.conf.json` 里的更新器公钥
- `src-tauri/resources/BepInExSource/*/BepInEx.zip`
- `src-tauri/resources/SourceForBuild/`
- `src-tauri/target/`
- `build/`
- `node_modules/`
