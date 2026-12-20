#!/usr/bin/env bash

# 常驻容器的主进程（resident.sh start 用它换掉了 sleep infinity，负责人 2026-12-20：
# 「容器运行需要输出日志」）：把统一日志根 /src/private/logs 下所有 *.log 的增量实时打到 stdout——
# PID 1 的 stdout 就是 docker logs 的内容，所以 docker logs -f 从此能看到容器里在跑的任务的输出。
# 纪律不变（2026-12-18 的落盘规矩）：命令的输出仍按 resident.sh 的规矩写进日志根（exec/detach 的 tee
# 与长任务自己的日志都在 /src/private/logs/<域>/ 下），这里的循环只做「文件 → docker logs」的镜像。
# 只尾随这一个根：/src/private 下的历史日志有上万个（旧逐局 trace），全扫一遍要分钟级，而且没意义——
# 历史翻文件。开场静默登记现有尺寸，docker logs 只带本次容器起来之后的增量。

set -u

# 统一日志的默认值（tools/league/logging.conf 是唯一配置处；环境变量已设的优先于 conf）。
while IFS='=' read -r key value; do
  [[ $key =~ ^[A-Z_]+$ && -z ${!key:-} ]] && export "$key=$value"
done < <(grep -E '^[A-Za-z_]+=' /src/tools/league/logging.conf 2>/dev/null)

LOGROOT="/src/${SOLOSTONE_LOGS_DIR:-private/logs}"
STATE=/tmp/.logtail
# 保留期（负责人 2026-12-20：「一些过期的日志要定期删除」）：清理由 logsetup.py --prune 做实现唯一定义处
# （tools/league/logsetup.py），这里每小时调它一次；只删统一日志根内的 .log，别处永远不碰。
mkdir -p "$STATE" "$LOGROOT"

key_of() { printf '%s' "$1" | md5sum | cut -c1-12; }

# 开场静默登记：只记尺寸，不回放历史（docker logs 只带本次容器起来之后的增量）。
find "$LOGROOT" -type f -name '*.log' 2>/dev/null |
while IFS= read -r f; do stat -c %s "$f" > "$STATE/$(key_of "$f")"; done

echo "resident console: streaming new bytes of $LOGROOT/**/*.log into docker logs (history lives in the files); prune runs hourly via logsetup"

last_prune=0
while true; do
  now=$(date +%s)
  if [ $((now - last_prune)) -ge 3600 ]; then
    last_prune=$now
    python3 -I -B /src/tools/league/logsetup.py --prune 2>/dev/null || true
  fi
  find "$LOGROOT" -type f -name '*.log' 2>/dev/null |
  while IFS= read -r f; do
    k=$(key_of "$f")
    of="$STATE/$k"
    size=$(stat -c %s "$f" 2>/dev/null) || continue
    off=$(cat "$of" 2>/dev/null || echo 0)
    if [ "$size" -gt "$off" ]; then
      echo "===== $(date +%H:%M:%S) ${f#$LOGROOT/}"
      tail -c +$((off + 1)) "$f" | sed "s/^/$(date +%H:%M:%S) /"
      echo "$size" > "$of"
    elif [ "$size" -lt "$off" ]; then
      # 截断或重建过的文件：从头来。
      echo "===== $(date +%H:%M:%S) ${f#$LOGROOT/} (truncated)"
      tail -c +1 "$f" | sed "s/^/$(date +%H:%M:%S) /"
      echo "$size" > "$of"
    fi
  done
  sleep 2
done
