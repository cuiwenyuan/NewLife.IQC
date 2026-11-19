# 15 · 开源 IQC / 质量检验系统竞品分析报告

> 版本：v1.0 ｜ 调研日期：2026-11-18 ｜ 调研对象：GitHub / Gitee 公开仓库与官方文档
> 目的：为 NewLife.IQC（制造业来料检验追踪系统）定位开源竞品格局、识别可借鉴能力与许可风险
> 数据口径：star / fork / 最近推送时间均通过 **GitHub REST API 与 Gitee API 实时抓取（2026-11-18）**；功能描述来自各项目 README 或官方文档，**未逐行审计源码**，凡属项目自述均标注「据 README」

---

## 0. 结论摘要

1. **垂直「来料检验（IQC）」开源项目没有成熟产品。** 搜到的专项项目 star 全部在 0–2 区间（`purui-qms` 0、`quality-ms` 0、`qualityControl` 0、`barcode-verifier` 0、`rew-iqc` 0），且大多为个人作品或实习项目，无社区、无发布节奏、无 Issue 响应。
2. **真正有生产级成熟度的是「通用 ERP 的质量模块」**：ERPNext（41.4k star，GPL-3.0）、Odoo（55.9k star，质检在企业版）、Carbon（2.8k star，AGPL-3.0 + 商业）。它们的质检是供应链里的一道闸门，**不是 IQC 专项深度系统**。
3. **.NET 技术栈的开源 QMS 几乎是空白**：最接近的 `C-realize/OpenQMS` 仅 33 star，且面向生命科学（偏差/文档/CAPA），不是制造业来料检验；`daobakaka/QualityManagementSystem`（ASP.NET Core，2 star）是汽车质量数据分析工具。**与 NewLife.IQC 同栈（.NET + 关系库 + SPA）且同场景的项目，本次调研未发现。**
4. **NewLife.IQC 的「逐件 × 逐项」二维网格 + 三级判定（L1 逐件 / L2 单项 / L3 整批）+ 关键项一票否决 + 禁止让步 + 复检链**，在全部开源竞品中**没有对应实现**。ERPNext 最强也只到「检验单 + 多次读数（reading_1..n）」，不是逐件矩阵模型。这是本项目最清晰的差异化壁垒。
5. **许可风险集中在 AGPL-3.0**：Carbon、OpenQMS 采用 AGPL-3.0，私有化内网部署若对外提供服务且修改过代码，会触发开源义务；`purui-qms` **没有 LICENSE 文件**（默认保留所有权利），功能清单可以读，代码不能拷。
6. 建议：**功能设计可大胆参考，代码一律不复制**；优先研究 ERPNext 的「检验模板 + 抽样 + 自动放行/拦截」流程模型与 `quality-ms` 的「检验计划版本化 + NCR/CAPA 闭环」；不建议把本项目扩成通用 QMS/ERP，那会与 ERPNext 正面竞争且失去 IQC 纵深优势。

---

## 1. 调研方法与口径

| 项 | 说明 |
| --- | --- |
| 检索平台 | GitHub、Gitee、各项目官方文档站 |
| 检索关键词 | `open source incoming quality control IQC`、`开源 质量管理系统 QMS 来料检验`、`open source QMS .NET ASP.NET Core`、`ERPNext quality inspection incoming`、`open source inspection management manufacturing` |
| 指标抓取 | `https://api.github.com/repos/{owner}/{repo}`、`https://gitee.com/api/v5/repos/{owner}/{repo}`，抓取字段：stargazers_count、forks_count、language、license.spdx_id、pushed_at、created_at |
| 筛选标准 | ① 与「来料/进货检验」或「制造业质量管理」直接相关；② 有可访问的公开仓库；③ 排除纯论文代码、纯缺陷检测模型（AOI 视觉）类项目 |
| 局限 | star 数≠质量，仅代表关注度；多个项目为单人开发，Issue/PR 数据不足以判断可维护性；功能判断依据 README，**未做部署实测**；Gitee 项目普遍缺少语言统计与 Issue 数据 |

---

## 2. 竞品全景

### 2.1 分层视图

```
平台型（ERP/MES 内含质量模块）
├── Odoo            55.9k★  Python    质检在企业版，社区版仓库未收录
├── ERPNext         41.4k★  Python    Quality Inspection 完整（GPL-3.0）
├── InvenTree        7.9k★  Python    库存/零件为主，附 StockItemTestResult（MIT）
└── Carbon           2.8k★  TS+Rust   ERP/MES/QMS open core（AGPL-3.0 + 商业）

专业 QMS（通用质量体系）
├── OpenQMS           33★   ASP.NET Core  生命科学 QMS（AGPL-3.0 + 商业）
├── quality-ms         0★   Laravel        制造业 QMS，证书/校准/NCR/CAPA（MIT）
└── purui-qms          0★   React          换流阀部件 IQC，功能最贴（无 LICENSE）

垂直 IQC 工具（单点场景）
├── barcode-verifier   0★   Python/Tkinter  PCBA 来料条码校验（MIT）
├── rew-iqc            0★   Python          扬声器来料频响 IQC（REW API）
├── qualityControl     0★   .NET MAUI      变压器厂 QC 录入（无 LICENSE）
└── QualityManagementSystem 2★ ASP.NET Core 汽车质量数据分析 + 一键 PPT（MIT）

国内 MES/QMS
├── hgyc-mom           1★   Java/RuoYi     MES 含 IQC/IPQC/OQC（Apache-2.0）
└── qmes               0★   Frappe         铸造 QMS（README 为测试文本，不采信）
```

### 2.2 总表

| # | 项目 | 平台 | 技术栈 | 许可 | ★ | Fork | 最近推送 | 定位 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | `odoo/odoo` | GitHub | Python | LGPL-3（社区）/ 商业 | 55,898 | 34,351 | 2026-11-18 | 通用 ERP |
| 2 | `frappe/erpnext` | GitHub | Python (Frappe) | GPL-3.0 | 41,416 | 13,558 | 2026-11-18 | 通用 ERP，质检完整 |
| 3 | `inventree/InvenTree` | GitHub | Python (Django) | MIT | 7,879 | 1,625 | 2026-11-18 | 库存/零件管理 |
| 4 | `crbnos/carbon` | GitHub | TypeScript + Rust + Supabase | AGPL-3.0 + 商业 | 2,846 | 397 | 2026-11-18 | ERP/MES/QMS open core |
| 5 | `C-realize/OpenQMS` | GitHub | ASP.NET Core (C#) | AGPL-3.0 + 商业 | 33 | 23 | 2026-04-13 | 轻量 QMS（生命科学） |
| 6 | `daobakaka/QualityManagementSystem` | GitHub | ASP.NET Core MVC | MIT | 2 | 0 | 2026-01-31 | 汽车质量数据分析 |
| 7 | `ritchiewang/hgyc-mom` | Gitee | Java（RuoYi 系） | Apache-2.0 | 1 | 0 | 2026-05-14 | MES 含 IQC/IPQC/OQC |
| 8 | `pasupathy-manikam-jr/quality-ms` | GitHub | Laravel 13 + Livewire | MIT | 0 | 0 | 2026-10-13 | 制造业 QMS |
| 9 | `bistuwangqiyuan/purui-qms` | GitHub | React + Netlify Functions | **无 LICENSE** | 0 | 0 | 2026-07-12 | 来料检验 QMS（功能最贴） |
| 10 | `dou186f/qualityControl` | GitHub | .NET MAUI + ASP.NET Core | **无 LICENSE** | 0 | 0 | 2026-11-12 | 变压器厂 QC 终端 |
| 11 | `dineshnaidu10/barcode-verifier` | GitHub | Python + Tkinter | MIT | 0 | 0 | 未抓取 | PCBA 条码 IQC |
| 12 | `audiomacgyver/rew-iqc` | GitHub | Python | 未抓取 | 0 | — | 未抓取 | 扬声器频响 IQC |
| 13 | `xjianq/qmes` | Gitee | Frappe | MIT | 0 | 0 | 2026-09-07 | 铸造 QMS（README 不可信，不纳入分析） |

> 说明：第 11、12 项来自搜索结果页，未单独调用 API 核对，仅作「垂直小工具存在」的佐证，不参与能力对比。

---

## 3. 分层分析

### 3.1 平台型：ERP 里的质量闸门

**ERPNext（最值得研究）**

据官方文档（goerpnext.com），Quality Inspection 支持：

- 三种检验类型：**Incoming（采购来料）/ Outgoing（出货）/ In Process（制程）**；
- **前置拦截**：物料主数据勾选「需要质检」后，采购收货单在质检完成并 Accepted 之前**无法提交**，库存不增加；
- 检验模板（Quality Inspection Template）：按物料复用，定义检验项与合格范围；
- 三类判据：**数值型（Min/Max 区间自动判 Rejected）、非数值型（Pass/Fail、Approved 等值匹配）、公式型（`reading_1 + reading_2 < 10` 等表达式）**；
- 抽样数量（sample size）+ 多次读数（reading_1..n）；
- 配套 NCR（不合格品报告，处置：退货/返工/报废/让步使用）、CAPA、供应商质量评分、批次质量追溯；
- 判定结果可触发动作规则：合格 → 自动放行入库；不合格 → 自动生成退货通知并锁定批次。

**与 NewLife.IQC 的关键差异**：ERPNext 是「一张检验单 + 若干读数」，**没有「每个检验项 × 每一件」的二维判定矩阵**，也没有「关键项一票否决 / 禁止让步 / 复检次数 +1」这类纵深规则。它的优势在于**与采购/库存/财务的强耦合**和**可配置判据引擎**。

**Odoo**

社区版仓库 `addons/quality_control`、`addons/quality_alert` 路径经 GitHub API 校验**均返回 404**（2026-11-18），即质检模块不在社区版；其 Quality 能力属企业版付费范围。对比价值有限，但可参考其「质量控制点（Control Point）挂在工序/收发货动作上」的建模方式。

**Carbon**

open core：仓库整体 AGPL-3.0，`packages/ee` 与 `*.ee.*` 文件为商业许可。QMS 部分在 `packages/quality/`，含 **Inspections、Non-conformance、CAPA**。据其文档与仓库结构，定位是「ERP + MES + QMS 一体」，偏复杂装配/合同制造。技术栈现代（TS + Rust + Supabase），但 AGPL 对私有化部署不友好，且体量大、落地成本高。

**InvenTree**

MIT 许可，库存/零件/BOM 管理为主。源码中确有 `StockItemTestResult` 类与 test template 机制（`stock/models.py`），可按零件定义测试项并记录结果。**但它是「库存项测试记录」，没有抽样规则、没有整批判定、没有 NCR/让步/复检流程**，不能算 IQC 系统。其价值是「MIT 许可 + 数据模型干净」，可作为「检验项模板」建模的参考。

### 3.2 专业 QMS

**OpenQMS（`C-realize/OpenQMS`，33★，AGPL-3.0 + 商业双许可）**

本次调研中**唯一一个 ASP.NET Core 技术栈的正经 QMS**，定位生命科学行业（15 年行业经验），轻量、云原生。但从其模块结构（Areas/Identity、Authorization、Controllers、Models、Reports、Services、Migrations）与行业定位看，重心在**质量体系文档、审批、电子记录合规（21 CFR Part 11 风格）**，不是制造业逐件检验。

对本项目的参考价值：**ASP.NET Core 下的 QMS 分层与权限/审计落地方式**，以及「商业 + AGPL 双许可」的发行策略。注意：**只能读架构思路，不能拷代码**（AGPL）。

**quality-ms（`pasupathy-manikam-jr/quality-ms`，0★，MIT）**

功能覆盖面在专业 QMS 里最完整（据 README）：

- 供应商材质证书（EN 10204 2.1/2.2/3.1/3.2、CoA、CoC）并与规格上下限自动比对；
- **批次追溯**（heat/batch/date code → 证书 → 检验 → NCR → CAPA）；
- **量具校准台账**（到期/逾期提醒、量具失效时的可疑检验清单）；
- **检验计划与检验**：按零件/材料/阶段**版本化**，实测值与 OK/not-OK 特性，样本量，且「只能用处于校准有效期内的量具录入」；
- NCR 自动从失败检验生成 → 处置审批 → 可打印报告；
- **CAPA（8D）八阶段门禁**、文档控制（ISO 9001 §7.5）、内审（§9.2）、仪表盘（NCR Pareto、ISO 9001 证据矩阵）；
- **电子签名 + 只追加审计轨迹**；英文/马来文/中文三语。

对本项目最有借鉴意义的两点：**① 检验计划版本化**（本项目 `PlanVersion` 已有雏形）；**② 「量具必须在校准有效期内」这类硬约束的建模方式**——如果后续要引入检具/量具管理，这是现成范式。MIT 许可，参考无风险。

**purui-qms（`bistuwangqiyuan/purui-qms`，0★，无 LICENSE）**

**业务契合度最高的一个**（据 README 自述）：换流阀组部件来料检验，覆盖 IQC/IPQC/OQC、报检单四色状态、自动关联检验标准、合格批免审批、超预警/超公差站内通知、MRB、客诉、CAPA/8D、LPA 评审、周期试验、量具、质量成本、全景追溯、SPC 报表；抽样支持 **AQL GB/T 2828.1**、固定、百分比三种；含质检员/质量工程师/管理员/供应商/客户五类角色的数据可见范围隔离。

必须强调：**仓库无 LICENSE 文件**，按著作权法默认「保留所有权利」。功能清单可作需求对照，**代码不可复制、不可衍生**。另外其 star = 0、2026-07 后再无推送，工程成熟度无法验证。

### 3.3 垂直 IQC 工具

都是单点工具，不构成系统级竞品：

| 项目 | 做什么 | 对本项目启示 |
| --- | --- | --- |
| `barcode-verifier`（MIT） | PCBA 来料条码校验，PASS/FAIL 全屏反馈、重复扫码检测、SQL Server 记录操作人/时间/工位/失败原因 | 「扫码即校验 + 全量留痕」的极简交互，可借鉴到收货扫码与防重复提交 |
| `rew-iqc` | 扬声器来料频响/THD/HOHD 对限值掩模自动判定 | 「测量数据直连仪器 + 限值判定」的自动化思路 |
| `qualityControl`（无 LICENSE） | 变压器厂 .NET MAUI 终端，读写分离双库，批量提交单事务回滚 | **MAUI 移动端录入 + 双库读写分离**，若本项目要做车间平板端可参考其分层 |

### 3.4 国内 MES/QMS

`hgyc-mom`（Gitee，Apache-2.0，1★）是 RuoYi 系 MES，质量管理模块的菜单结构与本项目高度相似：**检验项维护、缺陷管理、检验设备、检验模板、待检任务、来料检验、过程检验、出货检验**。许可友好（Apache-2.0），可作为「中文制造业术语与菜单组织」的对照样本；但 star=1、代码语言统计缺失，成熟度低。

`qmes`（Gitee，MIT，0★）README 正文为「测试测试测试」，**不采信**，仅记录存在。

---

## 4. 与 NewLife.IQC 的能力对比矩阵

图例：✅ 原生支持 ｜ ⚠️ 部分/需定制 ｜ ❌ 无 ｜ ? 未核实

| 能力维度 | NewLife.IQC | ERPNext | Carbon | OpenQMS | quality-ms | purui-qms | InvenTree |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 物料/供应商主数据 | ✅ | ✅ | ✅ | ⚠️ | ✅ | ✅ | ✅ |
| 检验方案（按物料） | ✅ | ✅ 模板 | ⚠️ | ⚠️ | ✅ 版本化 | ✅ 标准电子化 | ⚠️ 测试模板 |
| 方案版本 / 快照 | ✅ `PlanVersion` + 标准快照 | ⚠️ | ? | ⚠️ | ✅ 修订版 | ? | ❌ |
| 抽样规则（AQL/GB 2828.1） | ⚠️ 分类件数 5/3/1 或统一 | ⚠️ sample size 手填 | ⚠️ | ❌ | ⚠️ 样本量 | ✅ 三种抽样 | ❌ |
| **逐件 × 逐项 二维录入网格** | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ | ❌ |
| **L1 逐件 / L2 单项 / L3 整批 三级判定** | ✅ | ⚠️ 单级 | ⚠️ | ❌ | ⚠️ 特性级 | ⚠️ | ❌ |
| **关键项一票否决** | ✅ | ❌ | ❌ | ❌ | ⚠️ | ? | ❌ |
| **禁止让步 / 让步须批准人** | ✅ | ⚠️ 处置含 use-as-is | ⚠️ | ❌ | ✅ 处置审批 | ✅ MRB | ❌ |
| 缺陷照片（逐件级、多张） | ✅ | ⚠️ 附件 | ⚠️ | ⚠️ | ⚠️ | ? | ⚠️ 附件 |
| 检验报告导出（Excel/PDF） | ✅ 双语 | ✅ | ? | ✅ | ✅ 可打印 | ✅ | ⚠️ |
| 报告发送 / 渠道审计 | ✅ `SendLog` + 两段式确认 | ⚠️ 邮件 | ❌ | ❌ | ⚠️ 提醒邮件 | ⚠️ 通知 | ❌ |
| **复检链（InspectCount+1 指回原单）** | ✅ | ❌ | ❌ | ❌ | ❌ | ? | ❌ |
| NCR / CAPA / 8D | ❌ 未做 | ✅ | ✅ | ✅ | ✅ 8D 门禁 | ✅ | ❌ |
| 量具/校准台账 | ❌ 未做 | ⚠️ | ❌ | ❌ | ✅ 强约束 | ✅ | ❌ |
| 供应商质量评分 | ❌ 未做 | ✅ | ? | ❌ | ⚠️ | ✅ | ❌ |
| SPC / 统计看板 | ❌（B4 待做） | ✅ | ✅ | ⚠️ | ✅ Pareto | ✅ | ❌ |
| 外部 ERP 集成 API | ✅ 白名单 + Token + 幂等 | ✅ REST | ✅ API | ⚠️ | ❌ | ⚠️ 预留 | ✅ REST |
| 审计留痕（字段级 + DB 级双防线） | ✅ 19 表 × 8 列 | ⚠️ | ⚠️ | ✅ 电子签名 | ✅ 只追加轨迹 | ? | ⚠️ |
| 供应商数据隔离 | ✅ 部门绑定 + DTO 裁剪 | ⚠️ 门户 | ❌ | ⚠️ | ⚠️ 角色 | ✅ 五类角色 | ❌ |
| 私有化内网部署 | ✅ 设计前提 | ✅ | ✅ | ✅ | ✅ | ⚠️ Netlify 为主 | ✅ |
| 技术栈与本项目同源 | — | ❌ | ❌ | ⚠️ 同为 .NET | ❌ | ❌ | ❌ |
| 许可友好度（可安全参考代码） | — | ❌ GPL-3.0 | ❌ AGPL-3.0 | ❌ AGPL-3.0 | ✅ MIT | ❌ 无许可 | ✅ MIT |

> 矩阵说明：非本项目列仅依据本次调研可获取的文档信息，`?` 表示未核实；`⚠️` 表示存在相近能力但语义不完全等价。

---

## 5. 许可合规分析（重点）

用户明确重视许可合规，本节单独列示。判断基准：**私有化内网部署、不分发二进制、可能修改源码**。

| 项目 | 许可 | 私有化内网部署风险 | 可否拷贝代码 |
| --- | --- | --- | --- |
| ERPNext | GPL-3.0 | 不分发则义务不触发；一旦对外分发须开源衍生作品 | ❌ 不建议 |
| Odoo 社区版 | LGPL-3.0 | 相对宽松（动态链接不传染），但质检在企业版需付费 | ⚠️ 谨慎，模块边界要清晰 |
| Carbon | AGPL-3.0 + 商业 | **AGPL 的网络条款**：修改后通过网络向他人提供服务即须提供源码 | ❌ 不建议 |
| OpenQMS | AGPL-3.0 + 商业 | 同上；可向其购买商业许可 | ❌ 不建议 |
| InvenTree | MIT | 无实质限制，保留版权声明即可 | ✅ 可以 |
| quality-ms | MIT | 同上 | ✅ 可以 |
| `QualityManagementSystem` | MIT | 同上 | ✅ 可以 |
| hgyc-mom | Apache-2.0 | 保留声明 + 专利授权条款，商用友好 | ✅ 可以（注意 NOTICE） |
| **purui-qms** | **无 LICENSE** | **默认保留所有权利，连复制都不允许** | ❌ **绝对不可** |
| `qualityControl` | 无 LICENSE | 同上 | ❌ 不可 |
| barcode-verifier | MIT | 无实质限制 | ✅ 可以 |

**给本项目的三条硬规则**：

1. **只看设计，不搬代码**——AGPL/GPL 项目（ERPNext、Carbon、OpenQMS）连片段复制都要避免，尤其是判定引擎、权限、审计这类核心逻辑。
2. **无 LICENSE 的项目等同闭源**——`purui-qms` 功能清单可以当需求清单读，但一个字符都不能拷贝，也不要「改写式复制」（照样构成侵权）。
3. **MIT/Apache 项目可放心参考**——`quality-ms`（检验计划版本化、量具校准约束）、`InvenTree`（测试模板建模）、`hgyc-mom`（中文菜单术语）是三个安全且高价值的参考源。

---

## 6. 对本项目的启示

### 6.1 市场空位：逐件级深度是开源界的空白

开源质量软件呈现明显的「两头重、中间空」：

- **重**：通用 ERP/QMS（ERPNext、Carbon、OpenQMS）——体系全、耦合深，但检验粒度停在「单据 + 读数」；
- **轻**：单点工具（条码校验、频响判定、MAUI 录入终端）——解决一个动作，不构成流程；
- **空**：**「一个检验项 × 每一件」的逐件判定矩阵 + 关键项一票否决 + 复检链**——没有任何开源项目实现。

NewLife.IQC 恰好落在这个空位上。这不是「功能更多」，而是**判定模型不同**：ERPNext 判「这批收不收」，本项目判「这一件的这一项合不合格，进而这一项、这一批合不合格」，且不合格可以逐件挂照片、逐件追溯。对电子/装配类来料检验，这是刚需而非锦上添花。

### 6.2 可直接借鉴的功能设计（按来源）

| 借鉴点 | 来源 | 许可 | 怎么用 |
| --- | --- | --- | --- |
| 检验模板 + 判据三分类（数值区间 / 等值匹配 / 公式） | ERPNext | GPL（只读思路） | 本项目目前是「标准值 + 上下偏差 + 含边界开关」，可考虑补「公式型判据」以覆盖组合判定 |
| 质检未完成则阻断入库 | ERPNext | GPL（只读思路） | 当前本项目靠 Status 流转，可评估是否在收货侧加强制闸门 |
| 检验计划版本化 + 标准快照 | quality-ms | MIT | 已有 `PlanVersion` 与快照，可参考其「修订版审批」流程 |
| 量具必须在校准有效期内才能录入 | quality-ms | MIT | 若后续做检具管理，这是现成范式（当前 `Equipment` 只是文本字段） |
| 测试模板 + 测试结果数据模型 | InvenTree | MIT | 检验项字典的建模可对照，避免过度设计 |
| 中文制造业菜单术语（检验项/缺陷/检具/待检任务/来料·过程·出货） | hgyc-mom | Apache-2.0 | 统一本项目与国内用户的语言习惯 |
| 扫码即校验 + 重复扫码检测 + 全量留痕 | barcode-verifier | MIT | 收货扫码入口、防重复提交可借鉴 |

### 6.3 差异化建议

1. **把「逐件矩阵」做成产品标识**：文档、演示、对外介绍都以此为第一卖点，这是竞品无法快速补齐的（要改数据模型和判定引擎）。
2. **补 B4 统计分析时，直接对标 ERPNext 的「供应商来料合格率趋势」与 quality-ms 的「NCR Pareto」**，但统计维度要下沉到「检验项 × 件」，发挥逐件数据的优势。
3. **谨慎扩张**：NCR/CAPA/8D/量具/SPC 是 quality-ms 与 purui-qms 的强项，也是通用 QMS 的红海。建议以「不合格处置 + 复检」闭环为主轴，CAPA 只做到「记录 + 指回」，不与专业 QMS 拼体系完整度。
4. **保持私有化内网 + SQL Server + 国产化友好**的部署优势——这是 AGPL/open core 项目（Carbon、OpenQMS）和 SaaS 型项目（purui-qms 的 Netlify 形态）都不具备的。

### 6.4 不建议做的事

- ❌ 不要扩成通用 QMS/ERP 去对标 ERPNext——4 万 star 的生态与插件市场无法竞争；
- ❌ 不要引入 AGPL 代码「加速开发」——内网交付场景下许可污染代价极高；
- ❌ 不要照搬 `purui-qms` 的功能清单做「大而全」——它是 0 star、无许可、无维护的个人项目，功能多不等于可用。

---

## 7. 风险与待核实项

| 项 | 说明 |
| --- | --- |
| star 为快照 | 数据抓取于 2026-11-18，后续会变；`purui-qms`/`quality-ms` 等新项目 star 增长可能很快改变排序 |
| 功能未经实测 | 全部能力判断来自 README/文档，**未部署试用**；建议对 ERPNext 做一次 Docker 单机试用（半天），亲自走一遍 Incoming Inspection 以校准对比结论 |
| Gitee 数据缺失 | `hgyc-mom` 语言统计为 null、Issue 数据不可得，可维护性无法判断 |
| 未覆盖的商业产品 | 本报告只覆盖开源；商业 IQC/QMS（MasterControl、ETQ Reliance、SAP QM、Infor QM、西门子 Opcenter）在能力上远超上述开源项目，但不在本次调研范围 |
| 检索可能遗漏 | 关键词以中英文主流表述为主，可能漏掉非英语项目或私有仓库 |

---

## 附录 A：数据来源

| 项目 | 来源 URL | 抓取时间 |
| --- | --- | --- |
| erpnext | https://api.github.com/repos/frappe/erpnext | 2026-11-18 |
| odoo | https://api.github.com/repos/odoo/odoo | 2026-11-18 |
| InvenTree | https://api.github.com/repos/inventree/InvenTree | 2026-11-18 |
| Carbon | https://api.github.com/repos/crbnos/carbon ；LICENSE 原文 | 2026-11-18 |
| OpenQMS | https://api.github.com/repos/C-realize/OpenQMS | 2026-11-18 |
| quality-ms | https://api.github.com/repos/pasupathy-manikam-jr/quality-ms | 2026-11-18 |
| purui-qms | https://api.github.com/repos/bistuwangqiyuan/purui-qms | 2026-11-18 |
| QualityManagementSystem | https://api.github.com/repos/daobakaka/QualityManagementSystem | 2026-11-18 |
| qualityControl | https://api.github.com/repos/dou186f/qualityControl | 2026-11-18 |
| hgyc-mom | https://gitee.com/api/v5/repos/ritchiewang/hgyc-mom | 2026-11-18 |
| qmes | https://gitee.com/api/v5/repos/xjianq/qmes | 2026-11-18 |
| ERPNext 质检文档 | https://goerpnext.com/docs/erpnext/stock/quality-inspection | 2026-11-18 |
| Odoo 社区版质检模块 | https://api.github.com/repos/odoo/odoo/contents/addons/quality_control（404） | 2026-11-18 |
| InvenTree 测试结果类 | https://raw.githubusercontent.com/inventree/InvenTree/master/src/backend/InvenTree/stock/models.py | 2026-11-18 |

## 附录 B：检索关键词

```
open source incoming quality control IQC software github
开源 质量管理系统 QMS 来料检验 系统 github gitee
ERPNext Quality Inspection incoming inspection quality management module features
open source QMS .NET ASP.NET Core C# quality inspection management system github
open source inspection management system manufacturing quality
```

---

*报告完。如需将某一竞品扩展为深度试用报告（部署 + 走查 + 截图），可作为后续任务单独执行。*
