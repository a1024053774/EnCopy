same-model review

STATUS: FAIL

SUMMARY: 2 项 P1、2 项 P2，均由这组改动引入。另有一项需要在固定负载下定量的查询退化风险。

TARGET: 9f193e6 → 1d7989a (#202) → 1df4fec (#203) → e1ab316 (#205) → a16d26b (#206)。下方行号按 a16d26b。

EVIDENCE:
- [复测步骤](README.md) · [对照基准](bench.log) · [交互复现](probe.log) · [按命中位置对照](short.log) · [查询计划](plan.log) · [日期分组](group.log)
- 5 万条合成历史，最终版打开、输入 a、发票、performance 各自的首批数据中位数为 5.1、3.6、3.9、20.8 ms。两版脚本写出的 OUT 文件逐字节一致。计时止于模型调用返回。

FINDINGS:
- [P1] [Line.swift 446、478](https://github.com/a1024053774/EnCopy/blob/a16d26b312441516cfd026f9232bd1d82d6decb2/Sources/EnCopy/Line.swift#L446-L478) — 刷新无条件重选第一项。运行 probe.py，选中第二条，触发 SearchIndex.onChange，等待 800 ms，通过 Paster.pastePicked(plain: true) 读取私有剪贴板。主分支保留第二条，PR 取出第一条。索引回调入口见 Line.swift 949–958。刷新时应按 URL 保留有效选择，覆盖选项已滚到首批之外的情况。
- [P1] [Line.swift 487–493](https://github.com/a1024053774/EnCopy/blob/a16d26b312441516cfd026f9232bd1d82d6decb2/Sources/EnCopy/Line.swift#L487-L493) — 补齐占用主线程。probe.py 中输入 a，首批返回后 180 ms 到期的主队列任务约 956 ms 才执行。延迟调度只能取消还未启动的任务。应在后台计算或按小批次让出主线程，应用结果前核对查询、筛选、历史、绳上集合和打开状态。
- [P2] [History.swift 305–310](https://github.com/a1024053774/EnCopy/blob/a16d26b312441516cfd026f9232bd1d82d6decb2/Sources/EnCopy/History.swift#L305-L310) — 短词命中较老时，首批查询扫描代价高。short.sql 保持 152 条命中，最新 152 条约 0.2 ms，最旧 152 条约 51 ms。probe.py 的无匹配词「龘」在 Swift 入口约 163 ms。建议限制主线程扫描时间，增加稀疏、旧命中、无命中的首批与后续输入指标。
- [P2] [Line.swift 385、435–448](https://github.com/a1024053774/EnCopy/blob/a16d26b312441516cfd026f9232bd1d82d6decb2/Sources/EnCopy/Line.swift#L385-L448) — 首批与完整列表不一致。probe.py 同时戳记录由 352、227 变成 227、352。最新 160 个文件缺失时由 0 条变成 440 条。600 条同日记录的分组数从 120 变成 600。[BasketList.swift 65–74](https://github.com/a1024053774/EnCopy/blob/a16d26b312441516cfd026f9232bd1d82d6decb2/Sources/EnCopy/BasketList.swift#L65-L74) 用部分数据生成标题数量和空状态。两条路径要共享排序规则，未完成时区分加载中与空列表，未完整的分组暂不显示精确数。

COUNTEREXAMPLE:
- 同一套 600 条记录在 main 上顺序稳定、索引刷新后粘贴第二条、文件缺失时直接返回 440 条。新检查使用单调时间戳，没有覆盖上述变化。首批和最终 OUT 一致性不能替代选择与粘贴验证。

LIMITATIONS:
- 未操作真实前台和系统剪贴板，未复跑会开窗口的 scripts/check.sh。620 项通过来自工单。时序采样期间存在其他负载，不据此估算稳定倍数。没有测可见首帧、⌥C、收起 CPU。
- #202 的 item_used 还改变了普通搜索的查询计划。plan.sql 同库对照中，有索引的整表短词查询中位约 66 ms，无索引约 34 ms。bench.log 中绳上共用的 History.search 搜发票从 79.3 ms 到 206.3 ms。建议在固定负载补测绳上输入，检查首批专用索引对原查询的影响。

## #206 日期分组

原始 [group.log](group.log) 中完整打开中位数由 602.8 降到 380.1 ms。分组比较的首次差异在字节 38747、第 1214 行。原始种子按各自运行时刻生成。用相同算法只把生成时钟推迟 120 秒，复现同一字节、同一行的差异。用 5 万条相同时间戳，在午夜前、当天、次日零点分别比较两个版本的分组函数，三次标题和顺序均一致。详见 [fixed.log](fixed.log)。本轮支持保留这项优化，不据此保证所有日历设置行为。
