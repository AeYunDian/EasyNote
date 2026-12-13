# LanzouCli .NET 8

把蓝奏云的分享链接解析成**可直接下载的 CDN 直链**，同时支持文件夹分享的批量列表与批量直链。

> 这是对一份易语言 + 精易模块实现的 C# 重写。原版针对的是 `ajaxm.php` 老模板，站点换模板后已失效；本项目按 2025-12 / 2026-11 实际抓到的两代页面结构实现，并且**已在真实链接上跑通**（见文末「实测」）。

## 构建

```powershell
cd lanzou-cli
dotnet build -c Release
# 可执行文件：bin\Release\net8.0\lanzou.exe
```

需要 .NET 8 SDK（用 .NET 10 / 11 SDK 也能编译，目标框架仍是 net8.0）。

## 用法

```powershell
# 1. 无密码文件 → 直链
lanzou https://tres.lanzouq.com/i9Ibd3cuuv4b

# 2. 有密码文件
lanzou https://tres.lanzouq.com/ihq1L3cuuw7a -p fs33

# 3. 文件夹 → 列表（自动翻页）
lanzou -f https://tres.lanzouq.com/b0c8i6wb

# 4. 文件夹 → 列表 + 每个文件的直链
lanzou -f https://tres.lanzouq.com/b0c8i6wb --with-links

# 5. 输出 JSON，方便喂给别的程序
lanzou -f https://tres.lanzouq.com/b0c8i6wb --json

# 6. 每一步都打诊断日志（stdout 只留结果，日志走 stderr）
lanzou https://tres.lanzouq.com/i9Ibd3cuuv4b -v
```

| 参数 | 说明 |
|---|---|
| `-p, --password <密码>` | 提取密码 |
| `-f, --folder` | 强制按文件夹处理（链接路径以 `/b` 开头会自动识别） |
| `-n, --pages <数量>` | 文件夹最多翻多少页，默认 100 |
| `--with-links` | 逐个解析文件夹内文件的直链（每个间隔 800ms） |
| `--tools` | 追加“普通下载”通道参数 `&toolsdown` |
| `--json` | 文件夹模式输出 JSON |
| `-v, --verbose` | 把诊断信息打到 stderr |

退出码：`0` 成功 / `1` 失败 / `2` 用法错误。

stdout 只输出结果，所以可以直接管道：

```powershell
$link = lanzou https://tres.lanzouq.com/i9Ibd3cuuv4b
Invoke-WebRequest $link -OutFile .\file.txt
```

## 工作原理

### 无密码文件（两跳）

```
GET  https://xxx.lanzouq.com/iXXXX
       └─ 页面里只有一个空壳 + <iframe class="ifr2" src="/fn?<token>">
GET  /fn?<token>                      ← 真正的“下载解析页”
       ├─ var wp_sign   = 'UDZVawAx…'        签名令牌（原样回传）
       ├─ var ajaxdata  = 'twLf'             一次性 websignkey（同时用作 signs）
       ├─ var domain1   = 'https://apifile.woozooo.com/ajaxfile.php?file=<fid>'
       ├─ var domain2   = 'https://apifile.lanzouw.com/ajaxfile.php?file=<fid>'
       └─ var kdns      = 1                   DNS 劫持检测结果
POST <domain1>  action=downprocess&websignkey=…&signs=…&sign=…&websign=&kd=1&ves=1
       └─ {"zt":"1","dom":"https://developer…","url":"?<base64>"}
GET  <dom>/file/<url>                 ← 302，Location 就是 CDN 直链
```

几个必须照做的细节：

1. **`kd` 要带上**。`kdns` 由页面里那两个探针脚本决定（`developer4.lanrar.com/file/kdns.js`、`apifile.woozooo.com/killdnsweb.js`），脚本加载失败就置 0。本工具按正常网络发 `kd=1`，失败后自动用 `kd=0` 重试。
2. **`dom` 有时不可用**。实测中 `dom` 指向的 `developer4.lanrar.com/file/?…` 会返回一个 JS 挑战页（`var arg1='…'` 的混淆脚本），拿不到 `Location`；此时改用页面写死的兜底主机 `https://developer2oss.lanzouc.com:661`（非标准端口，绕过 DNS 污染）就能拿到 302。代码里两个都会试。
3. **中文要百分号编码**。`Uri.ToString()` 会把 `%E6%97%A0…` 还原成中文，粘到别的工具里容易出问题，所以统一用 `AbsoluteUri`。

### 有密码文件（密码页直接给 sign）

```
GET  https://xxx.lanzouq.com/iXXXX        ← 返回密码输入页
       ├─ var isngis = '';                ← 注意：声明两次，第二次才是真值
       ├─ var isngis = 'UzVWaFtq…';       ← sign
       └─ data : { 'action':'downprocess','sign':isngis,'kd':kdns,'p':密码 }
POST https://apifile.woozooo.com/ajaxfile.php?file=<fid>
       └─ {"zt":"1","dom":…,"url":…,"inf":"文件名"}
```

**这里最常见的一个坑**：`sign` 的变量被声明两次（空值 + 真值），用「取第一个匹配」的正则会拿到空串，服务端会回 `zt=0 文件无法识别`。因此解析令牌时统一取**最后一个非空赋值**。

### 文件夹（带翻页）

```
GET  https://xxx.lanzouq.com/bXXXX       ← 必须用移动端 UA，否则结构不同
       └─ data : { 'lx':2, 'fid':279821, 'uid':'223333', 'puid':'BDZQ…',
                   'pg':pgs, 'rep':'0', 't':ib0egb, 'k':_gyqi4, 'up':1 }
POST /filemoreajax.php?file=<fid>
       └─ {"zt":"1","text":[{id,name_all,size,time,icon,…}]}   pg++ 翻页，zt=4 表示到底
```

`t` / `k` 的值在页面里写的是**变量名**（`ib0egb`、`_gyqi4`），真值在 `var xxx = '…'` 里；`puid` 是绑定 UA/会话的游标，必须从页面取。`t` 是时间戳型令牌，有时效，长时间运行要重新拉页面。

## 和易语言原版的关键差异

| 环节 | 易语言原版 | 现在 |
|---|---|---|
| 换地址接口 | `/ajaxm.php` | `apifile.woozooo.com/ajaxfile.php?file=<fid>` |
| 页面锚点 | `url : ' /ajaxm.php?file=…` | `var domain1/domain2 = '…'`（字面量已消失） |
| 换地址参数 | `action=downprocess&sign=…&p=密码` | 无密码：`websignkey/signs/sign/websign/kd/ves`；有密码：`sign/kd/p` |
| 域名 | 隐含用分享页域名 | 必须用页面给的 `apifile.*`，主备两套 |
| 直链获取 | 读 302 Location | 一致，但要多试 `:661` 兜底主机 |
| 文件夹参数 | `lx/fid/pg/rep/t/k/pwd` | 多了 `uid/puid/up`，`t/k` 改成间接引用 |
| 文件夹翻页 | 只取第一页 | 循环 `pg++`，`zt=4` 或空页结束 |

## 故障排查

| 现象 | 大概率原因 | 处理 |
|---|---|---|
| `找不到 wp_sign` | 模板又换代 | 打开 `/fn?…` 响应原文，搜 `wp_sign`、`ajaxdata`、`domain` 重新定锚点 |
| `找不到 ifr2 iframe` | 链接其实有密码 | 加 `-p`；打开链接确认是否弹密码框 |
| `zt=0 文件无法识别` | sign 取空（重复声明）或 sign 过期 | 重新解析一次；确认取的是最后一个非空赋值 |
| `zt=0 密码错误` | 密码错 | 换密码 |
| `HTTP 200 但没有 Location` | 遇到了 JS 挑战页 | 已自动切 `:661` 兜底；若两者都这样，说明出口 IP 被风控 |
| `文件夹页里找不到 t / k` | 模板换代 | 抓 `data : { … }` 里的新字段名 |
| 中文文件名乱码 | 编码判断 | 页面是 UTF-8；JSON 里是 `\uXXXX`，`System.Text.Json` 会自动还原 |

## 实测（2026-11-22）

```
lanzou https://tres.lanzouq.com/i9Ibd3cuuv4b
→ https://pdf3.webgetstore.com/…/609dcdd4….txt?fn=%E6%97%A0%E5%AF%86%E7%A0%81%E5%A4%96%E9%93%BE.txt

lanzou https://tres.lanzouq.com/ihq1L3cuuw7a -p fs33
→ https://pdf3.webgetstore.com/…/4e882ddf….txt?fn=%E6%9C%89%E5%AF%86%E7%A0%81%E5%A4%96%E9%93%BE.txt

lanzou -f https://tres.lanzouq.com/b0c8i6wb
外链ID             大小         上传时间       文件名
iErYy3cv26je     15.0 B     2025-12-04   有密码外链.txt
ivmdk3cv26id     15.0 B     2025-12-04   无密码外链.txt
```

## 已知限制

- 直链是**带时效的签名地址**（路径里含 hash、`?fn=` 带文件名），拿到后要尽快用；过期重新解析即可。
- `dom` 主机对非浏览器 UA 会返回 JS 挑战页，本工具不执行 JS，靠 `:661` 兜底绕开；如果哪天这个兜底也失效，需要引入无头浏览器才能过挑战。
- 未实现：转存到自己网盘（页面里那个 `api.ilanzou.com/unproved/pd/url` 需要登录态）、断点续传、多线程下载。
- 站点域名会轮换（`lanzouq.com` / `lanzoui.com` / `lanzouw.com` …），代码一律从输入的链接推导域名，没有硬编码。

## 免责声明

仅用于解析**你自己有权访问**的分享链接（例如自己的文件、公开分享的公开资料）。请遵守站点服务条款与所在地法律，不要用于绕过访问控制、批量抓取他人文件或传播违法内容。
