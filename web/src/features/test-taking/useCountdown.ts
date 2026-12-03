import { useEffect, useState } from "react";

/** Seconds left until the deadline, updated every second. Never negative. */
export function useCountdown(deadline: string | null, now: () => number = Date.now): number {
  const left = () => (deadline ? Math.max(0, Math.floor((Date.parse(deadline) - now()) / 1000)) : 0);
  const [seconds, setSeconds] = useState(left);
  useEffect(() => {
    setSeconds(left());
    if (!deadline) return;
    const id = setInterval(() => setSeconds(left()), 1000);
    return () => clearInterval(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [deadline]);
  return seconds;
}

export const formatClock = (s: number) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`;
