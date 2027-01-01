-- 每趟车、每座城市只保留首次和末次站序。
-- 只要 A 市第一次停靠早于 B 市最后一次停靠，就存在 A → B 的直达区间。
-- 同一趟车即使多次往返，给每个方向最多贡献一次。
WITH visits AS (
    SELECT t.id, s.province, s.city, MIN(t.seq) AS first_seq, MAX(t.seq) AS last_seq
    FROM stop AS t JOIN station AS s ON s.code = t.code
    GROUP BY t.id, s.province, s.city
)
SELECT a.province AS from_province, a.city AS from_city,
       b.province AS to_province, b.city AS to_city, COUNT(*) AS trips
FROM visits AS a
JOIN visits AS b ON a.id = b.id AND a.first_seq < b.last_seq
WHERE a.province <> b.province OR a.city <> b.city
GROUP BY a.province, a.city, b.province, b.city
ORDER BY trips DESC, a.province, a.city, b.province, b.city;
