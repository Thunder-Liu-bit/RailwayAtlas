-- 分母使用库内区划目录，包括没有车站的城市。先按站码去重，避免车次多的站被重复计入。
WITH served AS (SELECT DISTINCT code FROM stop)
SELECT p.province, COUNT(DISTINCT a.city) AS cities,
       COUNT(DISTINCT CASE WHEN v.code IS NOT NULL THEN a.city END) AS served_cities,
       COUNT(s.code) AS stations, COUNT(v.code) AS served_stations
FROM admin_province AS p
LEFT JOIN admin_city AS a ON a.province = p.province
LEFT JOIN station AS s ON s.province = a.province AND s.city = a.city
LEFT JOIN served AS v ON v.code = s.code
GROUP BY p.province
ORDER BY served_cities DESC, p.province;
