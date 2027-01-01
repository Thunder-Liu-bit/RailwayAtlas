-- 以站码分组。同一趟车多次经过同站只算一趟，每次停靠都算一条记录。
SELECT s.code, s.name, s.province, s.city,
       COUNT(DISTINCT t.id) AS trips, COUNT(t.id) AS calls
FROM station AS s
LEFT JOIN stop AS t ON t.code = s.code
GROUP BY s.code, s.name, s.province, s.city
ORDER BY trips DESC, calls DESC, s.code;
