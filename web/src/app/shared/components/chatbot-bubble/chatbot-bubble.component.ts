import { Component, inject, signal, ElementRef, viewChild, OnInit, OnDestroy, OnChanges, SimpleChanges, Input, Output, EventEmitter } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { I18nService } from '../../../core/i18n/i18n.service';
import { AuthService } from '../../../core/auth/auth.service';
import { ChatHistoryService, StoredChatConversation } from '../../../core/services/chat-history.service';

interface ChatbotFaq {
  questionKey: string;
  answerKey: string;
}

/** Option offered under an assistant message; choosing it sends its label as the user's message (S12). */
export interface ChatQuickReply {
  id: string;
  label: string;
  kind: 'tournament' | 'otherTournament';
  /** Tournament id of a `tournament` option. */
  value?: string;
}

interface ChatMessage {
  role: 'user' | 'bot';
  text: string;
  timestamp: Date;
  quickReplies?: ChatQuickReply[];
}

/** Tournament the assistant can offer and match by name. */
export interface ChatbotTournamentOption {
  id: string;
  name: string;
  startDate?: string;
  createdAt?: string;
}

export type ChatbotMode = 'floating' | 'embedded';
export type ChatbotContext = 'general' | 'registrations' | 'players' | 'tournaments';

/** Tournaments offered as quick replies: the most recent by start date, then by creation. */
export const RECENT_TOURNAMENTS_LIMIT = 3;

export function recentTournaments(
  tournaments: readonly ChatbotTournamentOption[],
  limit = RECENT_TOURNAMENTS_LIMIT
): ChatbotTournamentOption[] {
  return [...tournaments]
    .sort((a, b) => (b.startDate ?? '').localeCompare(a.startDate ?? '') || (b.createdAt ?? '').localeCompare(a.createdAt ?? ''))
    .slice(0, limit);
}

/** Case and accent insensitive form used to match a typed tournament name. */
function normalizeName(value: string): string {
  return value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/\s+/g, ' ').trim();
}

function interpolate(template: string, params: Record<string, string>): string {
  return template.replace(/\{(\w+)\}/g, (match, name: string) => (name in params ? params[name] : match));
}

@Component({
  selector: 'app-chatbot-bubble',
  standalone: true,
  imports: [TranslatePipe, FormsModule],
  templateUrl: './chatbot-bubble.component.html',
  styleUrl: './chatbot-bubble.component.scss'
})
export class ChatbotBubbleComponent implements OnInit, OnChanges, OnDestroy {
  @Input() mode: ChatbotMode = 'floating';
  @Input() context: ChatbotContext = 'general';
  /** Tournaments of the active organization; the registrations context offers the most recent ones. */
  @Input() tournaments: ChatbotTournamentOption[] = [];
  @Output() modeChanged = new EventEmitter<ChatbotMode>();
  /** Id of the tournament chosen in the conversation, so the host page can select it too. */
  @Output() tournamentSelected = new EventEmitter<string>();

  readonly isOpen = signal(false);
  readonly selectedFaq = signal<number | null>(null);
  readonly chatMode = signal(false);
  readonly messages = signal<ChatMessage[]>([]);
  readonly userInput = signal('');
  readonly isTyping = signal(false);
  /** Tournament the conversation works with. */
  readonly selectedTournamentId = signal<string | null>(null);
  /** After "Other", the next typed message is the tournament name. */
  readonly awaitingTournamentName = signal(false);

  private readonly chatBody = viewChild<ElementRef>('chatBodyRef');
  private readonly i18nService = inject(I18nService);
  private readonly auth = inject(AuthService);
  private readonly history = inject(ChatHistoryService);
  /** Owner and context whose stored conversation the messages belong to (`null` until restored). */
  private restoredFor: string | null = null;
  private readonly openChatbotHandler = (e: Event) => this.handleOpenChatbot(e as CustomEvent);

  /** Track whether chatbot was visible before entering embedded mode */
  private wasVisibleBeforeEmbedded = false;

  constructor() {}

  /** Get context-specific greeting message */
  private getGreetingForContext(): string {
    switch (this.context) {
      case 'registrations':
        return this.i18nService.translate('chatbot.registrations.greeting');
      case 'players':
        return this.i18nService.translate('chatbot.players.greeting');
      case 'tournaments':
        return this.i18nService.translate('chatbot.tournaments.greeting');
      default:
        return this.i18nService.translate('chatbot.chat.greeting');
    }
  }

  /** The registrations greeting asks for the tournament, so it offers the most recent ones and "Other". */
  private greetingMessage(timestamp = new Date()): ChatMessage {
    const quickReplies = this.context === 'registrations' ? this.tournamentQuickReplies(recentTournaments(this.tournaments)) : [];
    return {
      role: 'bot',
      text: this.getGreetingForContext(),
      timestamp,
      ...(quickReplies.length ? { quickReplies } : {})
    };
  }

  private tournamentQuickReplies(options: readonly ChatbotTournamentOption[]): ChatQuickReply[] {
    if (options.length === 0) return [];
    return [
      ...options.map(t => ({ id: `tournament:${t.id}`, label: t.name, kind: 'tournament' as const, value: t.id })),
      { id: 'tournament:other', label: this.i18nService.translate('chatbot.registrations.otherTournament'), kind: 'otherTournament' }
    ];
  }

  readonly faqs: ChatbotFaq[] = [
    { questionKey: 'chatbot.faq.q1', answerKey: 'chatbot.faq.a1' },
    { questionKey: 'chatbot.faq.q2', answerKey: 'chatbot.faq.a2' },
    { questionKey: 'chatbot.faq.q3', answerKey: 'chatbot.faq.a3' },
    { questionKey: 'chatbot.faq.q4', answerKey: 'chatbot.faq.a4' },
    { questionKey: 'chatbot.faq.q5', answerKey: 'chatbot.faq.a5' },
    { questionKey: 'chatbot.faq.q6', answerKey: 'chatbot.faq.a6' }
  ];

  toggle(): void {
    // In embedded mode, toggle means close and return to floating
    if (this.mode === 'embedded') {
      this.modeChanged.emit('floating');
      return;
    }

    this.isOpen.update(v => !v);
    if (!this.isOpen()) {
      this.selectedFaq.set(null);
      this.chatMode.set(false);
    }
  }

  /**
   * Switches to embedded mode while preserving chatbot visibility state.
   * @param wasVisible Whether the chatbot was visible before switching to embedded
   */
  switchToEmbedded(wasVisible: boolean): void {
    this.wasVisibleBeforeEmbedded = wasVisible;
    this.mode = 'embedded';
    this.modeChanged.emit('embedded');
  }

  /**
   * Switches back to floating mode and restores previous visibility.
   */
  switchToFloating(): void {
    this.mode = 'floating';
    this.isOpen.set(this.wasVisibleBeforeEmbedded);
    if (!this.isOpen()) {
      this.chatMode.set(false);
      this.selectedFaq.set(null);
    }
    this.modeChanged.emit('floating');
  }

  ngOnInit(): void {
    window.addEventListener('zh-open-chatbot', this.openChatbotHandler);
    this.restoreConversation();
    this.ensureEmbeddedOpenState();
  }

  ngOnChanges(changes: SimpleChanges): void {
    this.restoreConversation();
    if (changes['mode']) {
      this.ensureEmbeddedOpenState();
    }
    // Tournaments that load after the greeting still reach its options while the user has not answered yet.
    if (changes['tournaments'] && this.messages().length === 1 && this.messages()[0].role === 'bot') {
      this.updateMessages(() => [this.greetingMessage(this.messages()[0].timestamp)]);
    }
  }

  ngOnDestroy(): void {
    window.removeEventListener('zh-open-chatbot', this.openChatbotHandler);
  }

  private handleOpenChatbot(event: CustomEvent): void {
    const message = event.detail?.message;
    this.restoreConversation();
    this.isOpen.set(true);
    this.chatMode.set(true);

    if (this.messages().length === 0) {
      this.updateMessages(() => [this.greetingMessage()]);
    }

    if (message) {
      // Send the pre-filled message
      this.updateMessages(msgs => [...msgs, {
        role: 'user',
        text: message,
        timestamp: new Date()
      }]);
      this.scrollToBottom();

      this.isTyping.set(true);
      setTimeout(() => {
        const reply = this.generateReply(message);
        this.updateMessages(msgs => [...msgs, {
          role: 'bot',
          text: reply,
          timestamp: new Date()
        }]);
        this.isTyping.set(false);
        this.scrollToBottom();
      }, 1000 + Math.random() * 500);
    }
  }

  selectFaq(index: number): void {
    this.selectedFaq.update(current => current === index ? null : index);
  }

  openChat(): void {
    this.restoreConversation();
    this.chatMode.set(true);
    if (this.messages().length === 0) {
      this.updateMessages(() => [this.greetingMessage()]);
    }
  }

  backToFaq(): void {
    this.chatMode.set(false);
  }

  sendMessage(): void {
    const text = this.userInput().trim();
    if (!text || this.isTyping()) return;

    this.updateMessages(msgs => [...msgs, {
      role: 'user',
      text,
      timestamp: new Date()
    }]);
    this.userInput.set('');
    this.scrollToBottom();

    this.isTyping.set(true);

    const awaitingName = this.awaitingTournamentName();
    setTimeout(() => {
      const reply = awaitingName ? this.matchTournament(text) : { text: this.generateReply(text) };
      this.updateMessages(msgs => [...msgs, {
        role: 'bot',
        timestamp: new Date(),
        ...reply
      }]);
      this.isTyping.set(false);
      this.scrollToBottom();
    }, 800 + Math.random() * 700);
  }

  /** Sends the option as the user's message; a tournament is selected, "Other" asks for its name. */
  selectQuickReply(reply: ChatQuickReply): void {
    if (this.isTyping()) return;

    this.updateMessages(msgs => [...msgs, { role: 'user', text: reply.label, timestamp: new Date() }]);
    this.scrollToBottom();
    this.isTyping.set(true);

    setTimeout(() => {
      const answer = reply.kind === 'tournament' && reply.value
        ? this.selectTournament(reply.value)
        : this.askTournamentName();
      this.updateMessages(msgs => [...msgs, { role: 'bot', timestamp: new Date(), ...answer }]);
      this.isTyping.set(false);
      this.scrollToBottom();
    }, 800 + Math.random() * 700);
  }

  /** "New conversation": forgets the stored conversation and starts again from the greeting. */
  newConversation(): void {
    if (this.isTyping()) return;
    const owner = this.ownerId();
    if (owner) this.history.clear(owner, this.context);
    this.awaitingTournamentName.set(false);
    this.selectedTournamentId.set(null);
    this.userInput.set('');
    this.updateMessages(() => [this.greetingMessage()]);
  }

  /**
   * The signed-in human the conversation is stored for; nothing is stored without a session or while impersonating
   * (the effective user differs from the real one), so a conversation never leaks between identities.
   */
  private ownerId(): string | null {
    const real = this.auth.realUser();
    const current = this.auth.currentUser();
    if (!real?.id || current?.id !== real.id) return null;
    return real.id;
  }

  /** Loads the stored conversation of the current owner and context once (again only if either changes). */
  private restoreConversation(): void {
    const owner = this.ownerId();
    const key = owner ? `${owner}|${this.context}` : null;
    if (key === this.restoredFor) return;
    const previous = this.restoredFor;
    this.restoredFor = key;
    const stored = owner ? this.history.load(owner, this.context) : null;
    if (stored && stored.messages.length > 0) {
      this.messages.set(stored.messages.map(message => ({ ...message, timestamp: new Date(message.timestamp) })));
      this.selectedTournamentId.set(stored.selectedTournamentId);
      this.awaitingTournamentName.set(stored.awaitingTournamentName);
      return;
    }
    if (previous !== null) {
      // The conversation in memory belongs to another identity or context: start a new one
      this.messages.set([]);
      this.selectedTournamentId.set(null);
      this.awaitingTournamentName.set(false);
      if (this.chatMode()) this.messages.set([this.greetingMessage()]);
    }
    this.persist();
  }

  /** Every change of the conversation goes through here so the stored copy stays current. */
  private updateMessages(change: (messages: ChatMessage[]) => ChatMessage[]): void {
    this.restoreConversation();
    this.messages.update(change);
    this.persist();
  }

  private persist(): void {
    const owner = this.ownerId();
    if (!owner || this.messages().length === 0 || `${owner}|${this.context}` !== this.restoredFor) return;
    const conversation: StoredChatConversation = {
      messages: this.messages().map(message => ({
        role: message.role,
        text: message.text,
        timestamp: message.timestamp.toISOString(),
        ...(message.quickReplies?.length ? { quickReplies: message.quickReplies } : {})
      })),
      selectedTournamentId: this.selectedTournamentId(),
      awaitingTournamentName: this.awaitingTournamentName()
    };
    this.history.save(owner, this.context, conversation);
  }

  private askTournamentName(): Pick<ChatMessage, 'text' | 'quickReplies'> {
    this.awaitingTournamentName.set(true);
    return { text: this.i18nService.translate('chatbot.registrations.askTournamentName') };
  }

  private selectTournament(tournamentId: string): Pick<ChatMessage, 'text' | 'quickReplies'> {
    const tournament = this.tournaments.find(t => t.id === tournamentId);
    this.awaitingTournamentName.set(false);
    this.selectedTournamentId.set(tournamentId);
    this.tournamentSelected.emit(tournamentId);
    return {
      text: interpolate(this.i18nService.translate('chatbot.registrations.tournamentSelected'), { name: tournament?.name ?? '' })
    };
  }

  /** One match is selected, several are offered (most recent first), none keeps asking with the recent ones. */
  private matchTournament(query: string): Pick<ChatMessage, 'text' | 'quickReplies'> {
    const wanted = normalizeName(query);
    const exact = this.tournaments.filter(t => normalizeName(t.name) === wanted);
    const matches = exact.length ? exact : this.tournaments.filter(t => normalizeName(t.name).includes(wanted));

    if (matches.length === 1) return this.selectTournament(matches[0].id);
    if (matches.length > 1) {
      return {
        text: interpolate(this.i18nService.translate('chatbot.registrations.tournamentAmbiguous'), { query }),
        quickReplies: this.tournamentQuickReplies(recentTournaments(matches))
      };
    }
    const quickReplies = this.tournamentQuickReplies(recentTournaments(this.tournaments));
    return {
      text: interpolate(this.i18nService.translate('chatbot.registrations.tournamentNotFound'), { query }),
      ...(quickReplies.length ? { quickReplies } : {})
    };
  }

  onKeyDown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      this.sendMessage();
    }
  }

  private scrollToBottom(): void {
    setTimeout(() => {
      const el = this.chatBody()?.nativeElement;
      if (el) {
        el.scrollTop = el.scrollHeight;
      }
    }, 50);
  }

  private generateReply(input: string): string {
    const lower = input.toLowerCase();

    if (lower.includes('torneo') || lower.includes('tournament')) {
      return this.i18nService.translate('chatbot.chat.reply.tournament');
    }
    if (lower.includes('inscri') || lower.includes('regist')) {
      return this.i18nService.translate('chatbot.chat.reply.registration');
    }
    if (lower.includes('plan') || lower.includes('precio') || lower.includes('price')) {
      return this.i18nService.translate('chatbot.chat.reply.plans');
    }
    if (lower.includes('deporte') || lower.includes('sport')) {
      return this.i18nService.translate('chatbot.chat.reply.sports');
    }
    if (lower.includes('organiza')) {
      return this.i18nService.translate('chatbot.chat.reply.organization');
    }
    if (lower.includes('complejo') || lower.includes('complex') || lower.includes('cancha') || lower.includes('court')) {
      return this.i18nService.translate('chatbot.chat.reply.complex');
    }
    if (lower.includes('hola') || lower.includes('hello') || lower.includes('hi') || lower.includes('olá')) {
      return this.i18nService.translate('chatbot.chat.reply.hello');
    }
    if (lower.includes('gracia') || lower.includes('thank') || lower.includes('obrigad')) {
      return this.i18nService.translate('chatbot.chat.reply.thanks');
    }

    return this.i18nService.translate('chatbot.chat.reply.default');
  }

  private ensureEmbeddedOpenState(): void {
    if (this.mode !== 'embedded') {
      return;
    }

    this.isOpen.set(true);
    this.chatMode.set(true);

    if (this.messages().length === 0) {
      this.updateMessages(() => [this.greetingMessage()]);
    }
  }
}
