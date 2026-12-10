#!/bin/sh
# Наблюдение процесса игры в Linux (WSL) средствами ОС: ps, /proc/<pid>/status, /proc/<pid>/fd, трасса системных вызовов
# (tools/pz03/ptrace_trace.py -- замена strace). МДК.01.04 ПЗ-3, Р1 и Р3.
#   sh tools/pz03/observe_linux.sh <каталог Linux-сборки> <каталог результата>
# Сценарий: приёмник журнала (log_sink.py) под трассировщиком, игра под трассировщиком с прогоном
#   -config decal-bounded-1000.json -decalProbe 100000 -probeRepeat 6 -probeDelay 6 -probeHold 6 -probeOut <out>/obs.csv -logSink 127.0.0.1:5058
# Снимки: 1) после запуска (сцена загружена), 2) во время серии (отчёт открыт), 3) после серии (отчёт опубликован).
BUILD=${1:?каталог сборки}; OUT=${2:?каталог результата}
HERE=$(cd "$(dirname "$0")" && pwd)
mkdir -p "$OUT"; rm -f "$OUT"/*.txt "$OUT"/obs.csv "$OUT"/game.log
python3 "$HERE/ptrace_trace.py" -o "$OUT/trace-sink.txt" -- python3 "$HERE/log_sink.py" --port 5058 --quiet > "$OUT/sink.txt" 2>&1 &
sleep 1
python3 "$HERE/ptrace_trace.py" -o "$OUT/trace-game.txt" -- "$BUILD/BeerAndDragon.x86_64" -batchmode -nographics \
  -logFile "$OUT/game.log" -config "$HERE/../pz04/configs/decal-bounded-1000.json" \
  -decalProbe 100000 -probeRepeat 6 -probeDelay 6 -probeHold 6 \
  -probeOut "$OUT/obs.csv" -logSink 127.0.0.1:5058 -probeQuit > /dev/null 2>&1 &

wait_line() { i=0; while ! grep -q "$1" "$OUT/game.log" 2>/dev/null; do sleep 0.2; i=$((i+1)); [ $i -gt 1500 ] && { echo "нет строки $1"; exit 1; }; done; }
snap() {
  pid=$(pgrep -n -x "BeerAndDragon.x")   # имя процесса (comm) усечено до 15 символов; -f нашёл бы трассировщик

  {
    echo "=== $1"
    echo "> ps -o pid,nlwp,rss,vsz,time -p $pid"
    ps -o pid,nlwp,rss,vsz,time -p "$pid"
    echo "> grep -E 'Threads|VmRSS|VmSize' /proc/$pid/status"
    grep -E "Threads|VmRSS|VmSize" "/proc/$pid/status"
    echo "> ls -l /proc/$pid/fd | всего / по типам"
    total=$(ls /proc/$pid/fd | wc -l)
    echo "дескрипторов: $total"
    ls -l /proc/$pid/fd 2>/dev/null | awk '{print $NF}' | sed -E 's/socket:.*/socket/; s/pipe:.*/pipe/; s/anon_inode:.*/anon_inode/; s#^/dev/.*#/dev/*#; s#^/(usr|lib).*#библиотеки/шрифты#' | sort | uniq -c | sort -rn | head -12
    echo "> ls -l /proc/$pid/fd | grep -E 'obs.csv|game_|\\.log|socket' (дескрипторы собственного кода)"
    ls -l /proc/$pid/fd 2>/dev/null | grep -E "obs.csv|logs/game_|socket" | awk '{print $(NF-2), $(NF-1), $NF}'
    echo "> ss -tnp | grep 5058"
    ss -tnp 2>/dev/null | grep 5058
    echo
  } >> "$OUT/snapshots.txt"
}
wait_line "Загружена сцена 'SampleScene'"; sleep 1; snap "1. после запуска: сцена загружена, серия не началась"
wait_line "открыт"; sleep 0.5; snap "2. во время сценария: серия идёт, отчёт открыт"
wait_line "строк 6"; sleep 1; snap "3. после сценария: отчёт опубликован, идёт -probeHold"
wait
echo "готово: $OUT"
