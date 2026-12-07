# 《战国：强国之路》工程约束

- 当前经营灰盒采用 config/realms29.json 的二十九国、三十六城剧本；保留原五城用于经营回归。已授权选国、领土归属、灭国、疆域与王都营造。展示实机截图和操作流程后等待经营面板易用性确认，届时再接入战斗。
- src/BattleCore 必须是纯 C# 确定性战斗模拟库。禁止引用 UnityEngine 或任何第三方 NuGet 包。只接收外围已反序列化的纯配置 DTO。逻辑结算参数从 config 读取。
- BattleCore.csproj 必须锁定 TargetFramework 为 netstandard2.1、LangVersion 为 9.0。禁止 C# 10+ 语法，包括文件范围命名空间、集合表达式、required、主构造函数、global using。保留 package.json 与 BattleCore.asmdef，确保能作为本地 UPM 包接入 Unity 6 LTS。
- tests/BattleCore.Tests 使用 NUnit，tools/BattleCore.Cli 提供无头入口。两者引用 BattleCore 并用 Newtonsoft.Json 读取配置，须能通过 dotnet test 与 dotnet run 执行。
- Unity 6 灰盒层必须以纯代码动态生成相机、UGUI 和几何编队表现。禁止要求在 Inspector 手动拖拽 Prefab 或组件引用。暂停、慢动作与倍速只改变 tick 调度。
- 依 PLAN.md 的阶段门推进；阶段 1 只用简版固定战果过账，不提前实现 Unity UI 或战斗高光。

- 自动测试默认使用无窗口入口或已验证不会抢占前台的后台方式。需要前台窗口进行实机交互时，先征得用户同意。
