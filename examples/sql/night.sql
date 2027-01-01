-- 夜间始发的研究口径为 22:00（含）至次日 06:00（不含），与跨日运行分开统计。
WITH journeys AS (
    SELECT id, MIN(dep) AS start_min, MAX(arr) AS end_min
    FROM stop GROUP BY id
), flags AS (
    SELECT (start_min % 1440 >= 1320 OR start_min % 1440 < 360) AS night,
           (end_min / 1440 > start_min / 1440) AS overnight
    FROM journeys
)
SELECT COUNT(*) AS trips, COUNT(CASE WHEN night THEN 1 END) AS night_starts,
       COUNT(CASE WHEN overnight THEN 1 END) AS overnight_trips,
       COUNT(CASE WHEN night AND overnight THEN 1 END) AS both
FROM flags;
