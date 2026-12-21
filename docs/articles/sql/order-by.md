# SQL - OrderBy (Whitelist Anti-Injection)

> **v3 套件**：`dotnet add package ZapLib.SqlServer`

SQL 的 `ORDER BY` 欄位名稱無法使用參數化查詢（`@sort`）。若直接把前端傳來的排序字串拼進 SQL，會形成嚴重的 SQL Injection 漏洞。

`OrderBy.WhiteList(...)` 透過欄位白名單過濾使用者輸入，只允許白名單內的欄位與 `asc` / `desc` 方向通過，其餘惡意片段一律剔除。

## Namespace

```csharp
using ZapLib.Utility.SQLString;
```

## Basic Usage

```csharp
// 建立白名單檢查器（v3 已修復重複呼叫與多執行緒安全，可宣告為 static readonly 共用）
private static readonly OrderBy.CheckSortColumn CheckBookSort =
    OrderBy.WhiteList("id", "name", "since", "b.created_at");

public async Task<ModelBook[]> SearchBooksAsync(string userSortInput)
{
    // 若使用者傳入："Name desc, evil; DROP TABLE Book, since asc"
    // 清理結果："name desc,since asc"
    string safeOrderBy = CheckBookSort(userSortInput, def_val: "id desc");

    await using SQL db = new SQL("DefaultConn");
    return await db.QuickQueryAsync<ModelBook>($"SELECT * FROM Book ORDER BY {safeOrderBy}");
}
```

## Rules & Behavior

| 輸入範例（白名單：`name`, `age`, `phone`） | 輸出結果 | 說明 |
|---|---|---|
| `"Name desc, Age, phone asc"` | `"name desc,age,phone asc"` | 忽略大小寫並正規化為小寫 |
| `"name desc, name asc"` | `"name desc"` | 同一次查詢中重複欄位自動去重 |
| `"name desc, unknown_col asc; DROP TABLE Users"` | `"name desc"` | 非白名單欄位與非法字元一律丟棄 |
| `"phone invalid_dir"` | `"phone"` | 非 `asc` / `desc` 的方向字會被忽略 |
| `null` 或 `""` | `def_val` | 空白輸入回傳指定的預設排序 |

## v3 重要改善

* **可重複呼叫與執行緒安全**：修復 v2 在委派內直接修改外層 `HashSet` 導致第二次呼叫白名單失效與併發競爭的 Bug；現在可安心存為 `static readonly` 供整個服務共用。
* **ReDoS 防護**：採用無回溯正則與 `1 秒` MatchTimeout，防止惡意長字串造成 CPU 耗盡。

## See Also

* [Query](query.md)
* [ExpParam](exp-param.md)
