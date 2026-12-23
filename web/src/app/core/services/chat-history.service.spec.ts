import { TestBed } from '@angular/core/testing';
import {
  CHAT_HISTORY_LIMIT,
  ChatHistoryService,
  StoredChatMessage,
  chatHistoryKey,
  clearAllChatHistory
} from './chat-history.service';

function message(index: number): StoredChatMessage {
  return { role: index % 2 ? 'user' : 'bot', text: `m${index}`, timestamp: new Date(2026, 0, 1, 0, index).toISOString() };
}

describe('ChatHistoryService', () => {
  let service: ChatHistoryService;

  beforeEach(() => {
    clearAllChatHistory();
    service = TestBed.inject(ChatHistoryService);
  });

  afterEach(() => {
    clearAllChatHistory();
    localStorage.removeItem('zh.collection-view.mode.test');
  });

  it('stores one conversation per user and context under a versioned key', () => {
    service.save('user-1', 'registrations', {
      messages: [{ ...message(0), quickReplies: [{ id: 'tournament:t-1', label: 'Copa', kind: 'tournament', value: 't-1' }] }],
      selectedTournamentId: 't-1',
      awaitingTournamentName: false
    });

    expect(chatHistoryKey('user-1', 'registrations')).toBe('zh.chatbot.v1.user-1.registrations');
    expect(service.load('user-1', 'registrations')).toEqual({
      messages: [{ ...message(0), quickReplies: [{ id: 'tournament:t-1', label: 'Copa', kind: 'tournament', value: 't-1' }] }],
      selectedTournamentId: 't-1',
      awaitingTournamentName: false
    });
    expect(service.load('user-1', 'players')).toBeNull();
    expect(service.load('user-2', 'registrations')).toBeNull();
  });

  it(`keeps only the latest ${CHAT_HISTORY_LIMIT} messages`, () => {
    const messages = Array.from({ length: CHAT_HISTORY_LIMIT + 10 }, (_, i) => message(i));
    service.save('user-1', 'players', { messages, selectedTournamentId: null, awaitingTournamentName: false });

    const stored = service.load('user-1', 'players')!;
    expect(stored.messages.length).toBe(CHAT_HISTORY_LIMIT);
    expect(stored.messages[0].text).toBe('m10');
    expect(stored.messages[CHAT_HISTORY_LIMIT - 1].text).toBe(`m${CHAT_HISTORY_LIMIT + 9}`);
  });

  it('reads a malformed entry as no conversation', () => {
    const key = chatHistoryKey('user-1', 'players');
    for (const raw of ['not json', '{"messages":"x"}', '{"messages":[{"role":"admin","text":"a","timestamp":"2026-01-01"}]}',
      '{"messages":[{"role":"bot","text":"a","timestamp":"yesterday"}]}']) {
      localStorage.setItem(key, raw);
      expect(service.load('user-1', 'players')).withContext(raw).toBeNull();
    }
  });

  it('clears one conversation, or every stored conversation without touching other keys', () => {
    const empty = { messages: [message(0)], selectedTournamentId: null, awaitingTournamentName: false };
    service.save('user-1', 'players', empty);
    service.save('user-1', 'registrations', empty);
    service.save('user-2', 'general', empty);
    localStorage.setItem('zh.collection-view.mode.test', 'grid');

    service.clear('user-1', 'players');
    expect(service.load('user-1', 'players')).toBeNull();
    expect(service.load('user-1', 'registrations')).not.toBeNull();

    service.clearAll();
    expect(service.load('user-1', 'registrations')).toBeNull();
    expect(service.load('user-2', 'general')).toBeNull();
    expect(localStorage.getItem('zh.collection-view.mode.test')).toBe('grid');
  });
});
