---
kind: frontend_style
name: Vue 3 + Ant Design Vue 企业级主题与 CSS 设计令牌系统
category: frontend_style
scope:
    - '**'
source_files:
    - vue/kevin.web.vue/package.json
    - vue/kevin.web.vue/vue.config.js
    - vue/kevin.web.vue/src/main.js
    - vue/kevin.web.vue/src/css/design-tokens.css
    - vue/kevin.web.vue/src/css/themes.css
    - vue/kevin.web.vue/src/css/enterprise-surface.css
    - vue/kevin.web.vue/src/css/buttons.css
    - vue/kevin.web.vue/src/css/pagination-enterprise.css
---

## 1. 使用的系统与工具

- **前端框架**：Vue 3 (`vue@^3.2.13`) + `vue-router@4`，构建工具为 `@vue/cli-service ~5.0.0`（`vue.config.js` 中通过 `defineConfig` 配置）。
- **UI 组件库**：`ant-design-vue@^4.2.6`，在 `src/main.js` 中全局引入 `import Antd from 'ant-design-vue'` 并 `app.use(Antd)`，同时引入其重置样式 `import 'ant-design-vue/dist/reset.css'`。
- **CSS 方法论**：原生 CSS + CSS 自定义属性（CSS Variables）+ 命名空间类（`.layout-container`、`.content-wrapper`），未使用 Sass/Less/Tailwind。样式文件集中在 `vue/kevin.web.vue/src/css/` 目录。
- **主题机制**：基于 CSS 变量 + 类名切换的“品牌色换肤”方案，移植自 Octop Dashboard 设计系统 v3（见 `design-tokens.css` 注释）。

## 2. 关键文件

- `vue/kevin.web.vue/package.json` — 声明 `ant-design-vue`、`axios`、`dayjs`、`codemirror` 等依赖及 `serve/build/lint` 脚本。
- `vue/kevin.web.vue/vue.config.js` — Vue CLI 配置，含 `/VarApi` 代理到 `http://localhost:9901`。
- `vue/kevin.web.vue/src/main.js` — 应用入口，注册 Antd、Router，并全局导入 `enterprise-surface.css`、`pagination-enterprise.css`。
- `vue/kevin.web.vue/src/css/design-tokens.css` — 设计令牌中心，定义 `--fn-*` 系列 CSS 变量（背景、品牌、文本、边框、阴影、圆角、过渡、侧边栏尺寸等）以及旧变量桥接（`--accent`、`--page-bg` 等）。
- `vue/kevin.web.vue/src/css/themes.css` — 7 个主题类（`.theme-enterprise`、`.theme-default`、`.theme-green`、`.theme-purple`、`.theme-darkblue`、`.theme-blackblue`、`.theme-simple-white`），每个仅覆盖 `--fn-color-brand` 与 `--fn-color-brand-hover`。
- `vue/kevin.web.vue/src/css/enterprise-surface.css` — 以 `@import './design-tokens.css'` 开头，统一将业务页中的深色玻璃风卡片/表格/输入框改写为浅色企业风表面，大量使用 `.content-wrapper .xxx { ... !important }` 覆盖 antd 默认样式。
- `vue/kevin.web.vue/src/css/buttons.css` — 全局按钮、输入框、选择框、复选框、单选框、日期选择器、开关的主题化样式，全部基于 `var(--accent)` / `var(--accent-hover)` / `var(--accent-soft)`。
- `vue/kevin.web.vue/src/css/pagination-enterprise.css`、`CardTable.css`、`MyTable.css`、`MyAIChat.css`、`UserList.css`、`UserProfile.css`、`UserRole.css`、`kevinHome.css`、`kevinLogin.css`、`management.css` — 各页面/模块的局部样式。

## 3. 架构与约定

### 3.1 设计令牌分层
`design-tokens.css` 采用三层结构（见文件头部注释）：
- **基础层**：`--fn-bg-*`、`--fn-text-*`、`--fn-border-*`。
- **语义层**：`--fn-color-success/danger/warning/info`。
- **区域层**：`--fn-sidebar-*`、`--fn-assistant-bubble-*`。
所有派生值（如 `--fn-color-brand-light`、`--fn-bg-hover`、`--fn-shadow-brand`）均通过 `color-mix(in srgb, var(--fn-color-brand) X%, transparent)` 从单一 `--fn-color-brand` 自动推导，因此“换品牌色只需覆盖 `--fn-color-brand`”。

### 3.2 主题切换机制
- `themes.css` 中每个主题类只设置 `--fn-color-brand` 和 `--fn-color-brand-hover`。
- `design-tokens.css` 末尾的 `.layout-container` 块重新声明所有品牌派生值与桥接变量，使历史 CSS 中的 `var(--accent)` 引用能随主题变化（注释说明这是为了绕开 CSS 自定义属性在 `:root` 上求值不跟随子元素覆盖的限制）。
- 主题类挂载在承载布局的容器上（如 `.layout-container`），由 App 层的 `syncBrand` 逻辑把上一次主题色写入 `html` 行内 `--fn-color-brand`（见 `themes.css` 对 `.theme-simple-white` 的注释说明）。

### 3.3 样式组织与覆盖策略
- 全局样式按职责拆分：`design-tokens.css`（令牌）、`themes.css`（主题）、`enterprise-surface.css`（antd 表面统一）、`buttons.css`（交互控件主题）、其余为页面/模块级 CSS。
- 由于直接覆盖 ant-design-vue 的默认样式，`enterprise-surface.css` 中大量使用 `.content-wrapper .ant-xxx { ... !important }` 形式，将 antd 卡片、表格、分页、输入框、搜索框、下拉选择等统一为白底浅灰边框的企业风格。
- 通过 `.content-wrapper` 作用域限定覆盖范围，避免污染全局；`main.js` 中仅导入 `enterprise-surface.css` 与 `pagination-enterprise.css`，其他 CSS 由各页面按需引入。

### 3.4 响应式与浏览器支持
- `package.json` 的 `browserslist` 配置为 `> 1%`, `last 2 versions`, `not dead`, `not ie 11`，即目标现代浏览器，无需 IE 兼容。
- 无独立的媒体查询断点文件，响应式能力依赖浏览器对 CSS 变量的原生支持。

## 4. 约定与约束

- **品牌色唯一来源**：新增主题时，应在 `themes.css` 中新增一个 `.theme-xxx` 类，仅覆盖 `--fn-color-brand` 与 `--fn-color-brand-hover`，其余派生值由 `design-tokens.css` 的 `color-mix` 自动计算（`themes.css` 顶部注释明确此约定）。
- **主题类挂载位置**：主题类需加在承载布局的容器上（如 `.layout-container`），因为 `design-tokens.css` 中品牌派生值的重新求值发生在该选择器下（`design-tokens.css` 第 151–187 行）。
- **antd 样式覆盖规范**：覆盖 antd 组件样式时使用 `.content-wrapper .ant-xxx` 选择器并配合 `!important`，以保持与既有业务样式的兼容性（`enterprise-surface.css` 全文件模式）。
- **颜色引用规范**：新样式应优先使用 `var(--fn-color-brand)`、`var(--accent)`、`var(--accent-hover)`、`var(--accent-soft)` 等设计令牌，而非硬编码十六进制色值（`design-tokens.css` 中已提供 `--accent`、`--accent-hover`、`--accent-soft` 桥接变量供历史代码无缝迁移）。
- **Antd 版本锁定**：`package.json` 固定 `ant-design-vue@^4.2.6`，且通过 `import 'ant-design-vue/dist/reset.css'` 引入其 reset 样式，确保组件样式基线一致。
- **构建产物**：开发/预发通过 `vue-cli-service serve --mode development|pre` 启动，生产构建走 `vue-cli-service build`，`vue.config.js` 中 `transpileDependencies: true` 保证第三方依赖被转译。
- **已知限制**：`design-tokens.css` 注释指出 antd 弹层渲染到 body 下，仍会吃 `:root` 默认品牌色，属于已知限制（`design-tokens.css` 第 156 行）。
