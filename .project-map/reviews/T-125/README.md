# EnCopy PR #202 → #203 → #205 → #206 复测

[修复复测](results.md)记录 T-125 的验证结果和测量边界。下文和 [原始评审](review.md) 保留修复之前的结论。

公开副本仅包含合成数据。临时目录名已替换为 <tmp>，复测路径已改为当前目录。

在仓库根目录运行下列命令。脚本只从已有 Git 对象导出临时副本，测量采用独立 home、私有剪贴板、合成记录。没有打开用户的 App 或发送按键。下列命令按顺序跑可减少负载干扰，本次部分编译、基准及探针有重叠。所有时间均为本机样本，不能当作 SwiftUI 可见帧的时间。

```sh
python3 .project-map/reviews/T-125/bench.py
python3 .project-map/reviews/T-125/probe.py
python3 .project-map/reviews/T-125/group.py
sqlite3 -bail :memory: < .project-map/reviews/T-125/short.sql
sqlite3 -bail :memory: < .project-map/reviews/T-125/plan.sql
```

同名 .log 保留本轮输出。初次执行需要 Git 对象 9f193e6、e1ab316、a16d26b，分别为 main、#205、#206。若缺少，可用 git fetch --no-tags --no-write-fetch-head origin refs/pull/206/head 取回这条提交链。

- bench 直接运行两版 scripts/perf.sh db 50000 并比较 OUT。脚本记录指定搜索结果和清理预览，不包括未搜索列表的分组、选中项和屏幕渲染。
- probe 使用原有 seed 与构建流程，临时增加测量入口。600 条中先让最新两条同一时间，检查补齐前后顺序。再让 600 条相隔一秒，选第二条，触发 SearchIndex.onChange，等 800 ms 后通过 Paster.pastePicked(plain: true) 验证私有剪贴板。最后移除本轮生成的最新 160 个文件，观察剩余记录能否首批返回。5 万条时，在首批计算返回后向主队列投递定时回调。冷打开一轮超过了 2.5 秒观察窗口，回调跨到了下一个查询，不能用该行精确估计打开耗时。
- group 比较 #205 和 #206 的完整打开耗时、分组标题和组内所有文件名顺序。另测常见和无匹配搜索词，以及补齐期间 180 ms 后到期的主线程任务。
- short 保持命中数均为 152，只改变它们的新旧位置，另测无匹配词。plan 对同一份内存数据库和同一查询比较有无 item_used 索引的查询计划与时间。两者都是 SQL 层验证。

分组对照首次出现第 1214 行差异。运行 `python3 .project-map/reviews/T-125/fixed.py` 重建固定时间输入。脚本提取两版分组函数与原随机生成逻辑，以相同时间戳和不同时钟分别比较，输出见 fixed.log。该对照只覆盖分组算法。
