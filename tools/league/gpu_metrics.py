"""单卡实验共用的设备级采样。显存为 nvidia-smi 观测峰值，包含其他进程。"""
import math
import statistics
import subprocess
import threading
import time


def _sample():
    raw = subprocess.run(
        ["nvidia-smi", "--query-gpu=name,driver_version,memory.used,memory.total,utilization.gpu",
         "--format=csv,noheader,nounits"], check=True, capture_output=True, text=True, timeout=10).stdout.strip()
    if len(raw.splitlines()) != 1:
        raise RuntimeError("benchmark requires one GPU visible to nvidia-smi")
    name, driver, used, total, util = (x.strip() for x in raw.split(","))
    used, total, util = map(float, (used, total, util))
    if not (name and driver and math.isfinite(total) and 0 <= used <= total and total > 0 and 0 <= util <= 100):
        raise ValueError("invalid nvidia-smi reading")
    return name, driver, used, total, util


class GpuMonitor:
    """同步检查设备，计时期间后台采样，退出时传播采样失败。"""
    def __init__(self, enabled=True):
        self.enabled = enabled
        self.stop = threading.Event()
        self.samples = []
        self.error = None

    def _read(self):
        name, driver, used, total, util = _sample()
        device = (name, driver, total)
        if self.samples and self.device != device:
            raise RuntimeError("GPU changed while measuring")
        self.device = device
        self.samples.append([round(time.monotonic() - self.start, 4), used, util])

    def _poll(self):
        try:
            while not self.stop.wait(.5):
                self._read()
        except Exception as exc:
            self.error = exc

    def __enter__(self):
        if self.enabled:
            self.start = time.monotonic()
            self._read()
            self.thread = threading.Thread(target=self._poll, daemon=True)
            self.thread.start()
        return self

    def __exit__(self, exc_type, exc, tb):
        if self.enabled:
            self.stop.set()
            self.thread.join()
            if exc_type is None:
                if self.error:
                    raise self.error
                self._read()

    def result(self):
        if not self.enabled:
            return {"enabled": False}
        name, driver, total = self.device
        return {"enabled": True, "gpu": name, "driver": driver, "total_mib": total,
                "peak_used_mib": max(x[1] for x in self.samples),
                "median_util_pct": statistics.median(x[2] for x in self.samples),
                "samples_s_mib_pct": self.samples}
