"use strict";
const HOST = "today_reminder";

// 只取主旨和信件編號（用來避免重複、之後打開這封信）。不使用內文、寄件人和附件。
const pick = m => ({ id: m.headerMessageId, subject: m.subject || "" });

async function send(by, messages) {
  if (!messages.length) return null;
  try {
    return await messenger.runtime.sendNativeMessage(HOST, { type: "add", by, mails: messages.map(pick) });
  } catch (e) {
    console.error("today_reminder", e);
    return { ok: false };
  }
}

// 短時間內標的星號合成一次送出，這樣一次標很多封時，程式才看得出來。
let starred = new Map(), timer = null;
messenger.messages.onUpdated.addListener((message, changed) => {
  if (changed.flagged === undefined) return;
  if (changed.flagged) starred.set(message.headerMessageId, message); else starred.delete(message.headerMessageId);
  clearTimeout(timer);
  timer = setTimeout(() => { const list = [...starred.values()]; starred = new Map(); send("star", list); }, 1000);
});

async function badge(tabId, r) {
  const text = r?.ok ? "✓" : "!";
  const title = r?.ok ? (r.running ? "已加入今天 todo" : "已記下，打開「今日提醒」後就會加入") : "連不上「今日提醒」。請打開它，從選單的「連結 Thunderbird」重新連結。";
  await messenger.messageDisplayAction.setBadgeBackgroundColor({ tabId, color: r?.ok ? "#1B7348" : "#B3261E" });
  await messenger.messageDisplayAction.setBadgeText({ tabId, text });
  await messenger.messageDisplayAction.setTitle({ tabId, title });
  setTimeout(() => {
    messenger.messageDisplayAction.setBadgeText({ tabId, text: "" }).catch(() => {});
    messenger.messageDisplayAction.setTitle({ tabId, title: "加入今天 todo" }).catch(() => {});
  }, 6000);
}

messenger.messageDisplayAction.onClicked.addListener(async tab => {
  const shown = await messenger.messageDisplay.getDisplayedMessages(tab.id);
  badge(tab.id, await send("button", shown.messages ?? shown));
});

messenger.menus.onClicked.addListener(async (info, tab) => {
  if (info.menuItemId !== "add") return;
  let page = info.selectedMessages, all = [];
  while (page) { all.push(...page.messages); page = page.id ? await messenger.messages.continueList(page.id) : null; }
  const r = await send("button", all);
  if (tab) badge(tab.id, r).catch(() => {});
});

messenger.runtime.onInstalled.addListener(() => {
  messenger.menus.create({ id: "add", title: "加入今天 todo", contexts: ["message_list"] });
  // 告訴程式附加元件裝好了，連結視窗會顯示「已連結」。
  messenger.runtime.sendNativeMessage(HOST, { type: "list" }).catch(e => console.error("today_reminder", e));
});
