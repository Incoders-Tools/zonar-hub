import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { ChatbotBubbleComponent, ChatbotTournamentOption, recentTournaments } from './chatbot-bubble.component';

const tournaments: ChatbotTournamentOption[] = [
  { id: 't-old', name: 'Apertura Otoño', startDate: '2026-03-01', createdAt: '2026-01-01T00:00:00Z' },
  { id: 't-new', name: 'Copa Verano', startDate: '2027-01-10', createdAt: '2026-10-01T00:00:00Z' },
  { id: 't-mid', name: 'Torneo Primavera', startDate: '2026-09-20', createdAt: '2026-06-01T00:00:00Z' },
  { id: 't-winter', name: 'Copa Invierno', startDate: '2026-07-05', createdAt: '2026-05-01T00:00:00Z' }
];

/** Longest simulated typing delay of the assistant (1.5 s). */
const REPLY_DELAY = 1600;

describe('ChatbotBubbleComponent', () => {
  let fixture: ComponentFixture<ChatbotBubbleComponent>;
  let component: ChatbotBubbleComponent;
  let element: HTMLElement;
  let selected: string[];

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [ChatbotBubbleComponent] }).compileComponents();
  });

  function render(context: 'registrations' | 'players', options: ChatbotTournamentOption[] = tournaments): void {
    fixture = TestBed.createComponent(ChatbotBubbleComponent);
    component = fixture.componentInstance;
    element = fixture.nativeElement;
    fixture.componentRef.setInput('mode', 'embedded');
    fixture.componentRef.setInput('context', context);
    fixture.componentRef.setInput('tournaments', options);
    selected = [];
    component.tournamentSelected.subscribe((id: string) => selected.push(id));
    fixture.detectChanges();
  }

  function chips(): HTMLButtonElement[] {
    return Array.from(element.querySelectorAll<HTMLButtonElement>('.chatbot__quick-reply'));
  }

  function chipLabels(): string[] {
    return chips().map(chip => chip.textContent?.trim() ?? '');
  }

  function messages(): string[] {
    return Array.from(element.querySelectorAll('.chatbot__message:not(.chatbot__typing)'))
      .map(message => message.textContent?.replace(/\s+/g, ' ').trim() ?? '');
  }

  function choose(label: string): void {
    const chip = chips().find(c => c.textContent?.trim() === label);
    if (!chip) throw new Error(`${label} chip not rendered`);
    chip.click();
    fixture.detectChanges();
    tick(REPLY_DELAY);
    fixture.detectChanges();
  }

  function type(text: string): void {
    component.userInput.set(text);
    component.sendMessage();
    fixture.detectChanges();
    tick(REPLY_DELAY);
    fixture.detectChanges();
  }

  it('orders the tournaments by start date, then creation, and keeps the 3 most recent', () => {
    expect(recentTournaments(tournaments).map(t => t.id)).toEqual(['t-new', 't-mid', 't-winter']);
    expect(recentTournaments([
      { id: 'a', name: 'A', createdAt: '2026-01-01T00:00:00Z' },
      { id: 'b', name: 'B', createdAt: '2026-02-01T00:00:00Z' }
    ]).map(t => t.id)).toEqual(['b', 'a']);
  });

  it('offers the last 3 tournaments and "Otro" under the registrations greeting', () => {
    render('registrations');

    expect(messages()[0]).toContain('¿En qué torneo querés registrar participantes?');
    expect(chipLabels()).toEqual(['Copa Verano', 'Torneo Primavera', 'Copa Invierno', 'Otro']);
    const group = element.querySelector('.chatbot__quick-replies');
    expect(group?.getAttribute('role')).toBe('group');
    expect(group?.getAttribute('aria-label')).toBe('Respuestas sugeridas');
    expect(chips().every(chip => chip.type === 'button')).toBeTrue();
  });

  it('adds the options when the tournaments arrive after the greeting', () => {
    render('registrations', []);
    expect(chips().length).toBe(0);

    fixture.componentRef.setInput('tournaments', tournaments);
    fixture.detectChanges();

    expect(chipLabels()).toEqual(['Copa Verano', 'Torneo Primavera', 'Copa Invierno', 'Otro']);
  });

  it('sends a chosen tournament as the user message and selects it', fakeAsync(() => {
    render('registrations');

    choose('Torneo Primavera');

    expect(messages()[1]).toBe('Torneo Primavera');
    expect(messages()[2]).toBe('Perfecto, trabajamos con "Torneo Primavera". Pegá o escribí los participantes que querés inscribir.');
    expect(selected).toEqual(['t-mid']);
    expect(component.selectedTournamentId()).toBe('t-mid');
    expect(chips().length).toBe(0);
  }));

  it('asks for the name after "Otro" and selects the tournament the user types', fakeAsync(() => {
    render('registrations');

    choose('Otro');
    expect(messages()[1]).toBe('Otro');
    expect(messages()[2]).toBe('Escribí el nombre del torneo y lo busco.');
    expect(selected).toEqual([]);

    type('apertura otono');

    expect(messages()[4]).toBe('Perfecto, trabajamos con "Apertura Otoño". Pegá o escribí los participantes que querés inscribir.');
    expect(selected).toEqual(['t-old']);
  }));

  it('offers the matching tournaments when the typed name matches several', fakeAsync(() => {
    render('registrations');
    choose('Otro');

    type('copa');

    expect(messages()[4]).toBe('Encontré varios torneos con "copa". ¿Cuál es?');
    expect(chipLabels()).toEqual(['Copa Verano', 'Copa Invierno', 'Otro']);
    expect(selected).toEqual([]);

    choose('Copa Invierno');
    expect(selected).toEqual(['t-winter']);
  }));

  it('keeps asking when no tournament matches the typed name', fakeAsync(() => {
    render('registrations');
    choose('Otro');

    type('Master final');

    expect(messages()[4]).toBe('No encontré un torneo con "Master final". Probá con otra parte del nombre o elegí uno de la lista.');
    expect(chipLabels()).toEqual(['Copa Verano', 'Torneo Primavera', 'Copa Invierno', 'Otro']);
    expect(selected).toEqual([]);

    type('primavera');
    expect(selected).toEqual(['t-mid']);
  }));

  it('keeps the players greeting without options and answers typed messages as before', fakeAsync(() => {
    render('players');

    expect(messages()[0]).toContain('Soy el asistente de jugadores');
    expect(chips().length).toBe(0);

    type('hola');

    expect(messages()[2]).toBe('¡Hola! ¿En qué puedo ayudarte hoy?');
    expect(selected).toEqual([]);
  }));

  it('shows no options in the registrations greeting when the organization has no tournaments', () => {
    render('registrations', []);

    expect(messages()[0]).toContain('¿En qué torneo querés registrar participantes?');
    expect(chips().length).toBe(0);
  });
});
