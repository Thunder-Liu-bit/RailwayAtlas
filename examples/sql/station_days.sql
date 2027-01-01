-- 按到达日分桶，始发站使用发车日。把 BJP 改为其他电报码即可。
SELECT COALESCE(arr, dep) / 1440 AS day_offset, COUNT(*) AS calls
FROM stop
WHERE code = 'BJP'
GROUP BY day_offset
ORDER BY day_offset;
