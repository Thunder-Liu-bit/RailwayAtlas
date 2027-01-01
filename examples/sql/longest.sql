-- 完整运行图中，只有末站 dep 为空。分钟数已含跨日偏移。
SELECT t.id, t.numbers, a.code AS origin, b.code AS destination,
       b.arr - a.dep AS minutes, b.seq + 1 AS stops
FROM trip AS t
JOIN stop AS a ON a.id = t.id AND a.seq = 0
JOIN stop AS b ON b.id = t.id AND b.dep IS NULL
ORDER BY minutes DESC, t.id
LIMIT 10;
