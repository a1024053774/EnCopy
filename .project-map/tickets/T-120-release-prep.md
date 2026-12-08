---
id: T-120
title: 0.4.7 发版准备但不发布
type: build
status: closed
blocked_by: [T-119]
claimed_by: devin
supersedes:
---

## What to build

准备 Mac 版 0.4.7，但不建 tag、不建 Release、不跑 `gh release`、不改 `docs/index.html`：

- `scripts/build-app.sh` 的 `VERSION` 改成 0.4.7。
- `WhatsNew.entries` 加 0.4.7，用用户看得懂的话写识图恢复、长历史更快、收起省电、大 TIFF。
- 起草发布说明：第一段是更新确认框里的新东西，后面写未公证 DMG 的「仍要打开」步骤。
- 列出产品页要改的位置，只列不改。
- 跑 `scripts/check.sh` 和 `scripts/build-app.sh`。

## Acceptance

- [x] 版本号和 What's new 都改好，两种语言的字符串检查通过。
- [x] 发布说明和产品页修改清单写好。
- [x] 检查和构建通过；没有任何发布动作。

## Resolution

完成。

- `scripts/build-app.sh` 的版本是 0.4.7；构建出的 `build/EnCopy Dev.app` 的 `CFBundleShortVersionString` 也是 0.4.7。
- `WhatsNew.entries` 增加 0.4.7 四条用户可见变化，英文和简中字符串都补齐。
- 发布说明草稿在 `.project-map/release-0.4.7.md`；产品页只列出要改的位置，`docs/index.html` 未改。
- 证据：`evidence/T-120/check-green.log`（`scripts/check.sh`，582 checks passed）；`evidence/T-120/build.log`（`scripts/build-app.sh` 成功，ad hoc 签名）。
- 未建 tag，未建 Release，未跑 `gh release`。
