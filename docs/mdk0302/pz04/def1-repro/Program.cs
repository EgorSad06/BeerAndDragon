using System;
// Минимальное воспроизведение DEF-1 на версии до исправления (AmmoMagazine.before-DEF-1.cs.txt)
var m = new AmmoMagazine(2, 16, 40, float.PositiveInfinity);
Console.WriteLine($"1. new AmmoMagazine(2, 16, 40, reloadTime: +∞) -> исключения нет; магазин {m.Magazine}, запас {m.Reserve}");
m.TryFire(); m.TryFire();
Console.WriteLine($"2. два выстрела -> магазин {m.Magazine}");
Console.WriteLine($"3. TryStartReload(now: 10) -> {m.TryStartReload(10f)}");
foreach (float t in new[] { 10.9f, 60f, 3600f, 1e9f })
    Console.WriteLine($"4. Tick(now: {t}) -> перенесено {m.Tick(t)}, идёт перезарядка {m.IsReloading}, TryFire -> {m.TryFire()}");
Console.WriteLine("Итог: перезарядка не завершается никогда, оружие заблокировано (FireResult.Blocked) до конца уровня");
