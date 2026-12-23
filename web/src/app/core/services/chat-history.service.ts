import { Injectable } from '@angular/core';

/** Option stored with an assistant message (the tournament quick replies of the registrations assistant). */
export interface StoredChatQuickReply {
  id: string;
  label: string;
  kind: 'tournament' | 'otherTournament';
  value?: string;
}

export interface StoredChatMessage {
  role: 'user' | 'bot';
  text: string;
  /** ISO 8601 timestamp. */
  timestamp: string;
  quickReplies?: StoredChatQuickReply[];
}

/** One assistant conversation of one user in one context: the chat text and the state of its open question. */
export interface StoredChatConversation {
  messages: StoredChatMessage[];
  selectedTournamentId: string | null;
  awaitingTournamentName: boolean;
}

/** Bump the version when the stored shape changes: older entries are then ignored and removed at logout. */
export const CHAT_HISTORY_KEY_PREFIX = 'zh.chatbot.';
export const CHAT_HISTORY_VERSION = 'v1';
/** Only the latest messages are kept. */
export const CHAT_HISTORY_LIMIT = 50;

export function chatHistoryKey(ownerId: string, context: string): string {
  return `${CHAT_HISTORY_KEY_PREFIX}${CHAT_HISTORY_VERSION}.${ownerId}.${context}`;
}

/** Removes every stored conversation of every user and version; the session ends with it (logout). */
export function clearAllChatHistory(storage: Storage | null = safeLocalStorage()): void {
  if (!storage) return;
  try {
    const keys: string[] = [];
    for (let i = 0; i < storage.length; i++) {
      const key = storage.key(i);
      if (key?.startsWith(CHAT_HISTORY_KEY_PREFIX)) keys.push(key);
    }
    keys.forEach(key => storage.removeItem(key));
  } catch {
    // storage unavailable
  }
}

function safeLocalStorage(): Storage | null {
  try {
    return typeof localStorage === 'undefined' ? null : localStorage;
  } catch {
    return null;
  }
}

function isQuickReply(value: unknown): value is StoredChatQuickReply {
  const reply = value as StoredChatQuickReply;
  return !!reply && typeof reply.id === 'string' && typeof reply.label === 'string'
    && (reply.kind === 'tournament' || reply.kind === 'otherTournament')
    && (reply.value === undefined || typeof reply.value === 'string');
}

function isMessage(value: unknown): value is StoredChatMessage {
  const message = value as StoredChatMessage;
  return !!message && (message.role === 'user' || message.role === 'bot')
    && typeof message.text === 'string'
    && typeof message.timestamp === 'string' && !Number.isNaN(Date.parse(message.timestamp))
    && (message.quickReplies === undefined || (Array.isArray(message.quickReplies) && message.quickReplies.every(isQuickReply)));
}

/**
 * Assistant conversations kept in `localStorage`, one entry per user and context
 * (`zh.chatbot.v1.<userId>.<context>`), so a conversation survives leaving and reopening a screen (S2).
 * Only the chat text, its quick replies and the open question are stored; malformed entries read as empty.
 */
@Injectable({ providedIn: 'root' })
export class ChatHistoryService {
  load(ownerId: string, context: string): StoredChatConversation | null {
    const storage = safeLocalStorage();
    if (!storage) return null;
    try {
      const raw = storage.getItem(chatHistoryKey(ownerId, context));
      if (!raw) return null;
      const parsed = JSON.parse(raw) as Partial<StoredChatConversation>;
      if (!parsed || !Array.isArray(parsed.messages) || !parsed.messages.every(isMessage)) return null;
      return {
        messages: parsed.messages.slice(-CHAT_HISTORY_LIMIT),
        selectedTournamentId: typeof parsed.selectedTournamentId === 'string' ? parsed.selectedTournamentId : null,
        awaitingTournamentName: parsed.awaitingTournamentName === true
      };
    } catch {
      return null;
    }
  }

  save(ownerId: string, context: string, conversation: StoredChatConversation): void {
    const storage = safeLocalStorage();
    if (!storage) return;
    const stored: StoredChatConversation = {
      messages: conversation.messages.slice(-CHAT_HISTORY_LIMIT),
      selectedTournamentId: conversation.selectedTournamentId,
      awaitingTournamentName: conversation.awaitingTournamentName
    };
    try {
      storage.setItem(chatHistoryKey(ownerId, context), JSON.stringify(stored));
    } catch {
      // storage unavailable or full: the conversation stays in memory only
    }
  }

  clear(ownerId: string, context: string): void {
    try {
      safeLocalStorage()?.removeItem(chatHistoryKey(ownerId, context));
    } catch {
      // storage unavailable
    }
  }

  clearAll(): void {
    clearAllChatHistory();
  }
}
