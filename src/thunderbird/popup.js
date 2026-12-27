"use strict";
(async () => {
  const note = document.getElementById("note");
  let r;
  try { r = await messenger.runtime.sendNativeMessage("today_reminder", { type: "list" }); } catch (e) { console.error(e); }
  if (!r?.ok) { note.textContent = "連不上「今日提醒」。請打開它，從三條線選單的「連結 Thunderbird」重新連結。"; return; }
  document.documentElement.className = r.color;
  document.getElementById("day").textContent = r.day;
  for (const t of r.tasks) {
    const li = document.createElement("li"); li.className = t.state;
    const add = (cls, text) => { const s = document.createElement("span"); s.className = cls; s.textContent = text; li.append(s); };
    add("box", ""); add("title", t.title); li.title = t.title + (t.state === "doing" ? "（進行中）" : "");
    if (t.time) add("time", t.time);
    document.getElementById("list").append(li);
  }
  const open = r.tasks.filter(t => t.state !== "done").length;
  note.textContent = !r.tasks.length ? "今天還沒有任務。" : (open ? `還有 ${open} 件` : "今天的事都做完了") + (r.running ? "" : "。「今日提醒」沒有在執行，不會跳提醒。");
})();
