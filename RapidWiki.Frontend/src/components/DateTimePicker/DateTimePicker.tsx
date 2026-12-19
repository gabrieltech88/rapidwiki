import { Select } from "@/design-system/Selectors";
import { Popover } from "@base-ui/react/popover";
import { CalendarDays, ChevronLeft, ChevronRight, Clock3, X } from "lucide-react";
import { useEffect, useLayoutEffect, useRef, useState, type KeyboardEvent } from "react";

import { dayValue, formatLocal, localDay, pad, parseDate, parseLocal } from "./dateTime";
import styles from "./DateTimePicker.module.css";

const INVALID_DATE = "Informe uma data e hora válidas no formato dd/MM/aaaa HH:mm.";
const months = new Intl.DateTimeFormat("pt-BR", { month: "long" });
const dayLabel = new Intl.DateTimeFormat("pt-BR", { dateStyle: "full" });
const weekdays = ["Dom", "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb"];

interface Props {
    id: string;
    label: string;
    value: string;
    onChange: (value: string) => void;
    dateOnly?: boolean;
    min?: string;
    max?: string;
    required?: boolean;
    disabled?: boolean;
}

export function DateTimePicker({ id, label, value, onChange, dateOnly, min, max, required, disabled }: Props) {
    const [open, setOpen] = useState(false);
    const [manual, setManual] = useState<{ value: string; text: string; error: string } | null>(null);
    const input = useRef<HTMLInputElement>(null);
    const error = manual?.value === value ? manual.error : undefined;

    function inRange(day: string) {
        return (!min || day >= min) && (!max || day <= max);
    }

    useLayoutEffect(() => {
        input.current?.setCustomValidity(error || "");
    }, [error]);

    function commit(next: string) {
        setManual(null);
        onChange(next);
    }

    return (
        <Popover.Root open={open} onOpenChange={setOpen}>
            <div className={styles.field}>
                <input
                    ref={input}
                    id={id}
                    type="text"
                    data-date-time
                    aria-label={label}
                    placeholder={dateOnly ? "dd/mm/aaaa" : "dd/mm/aaaa hh:mm"}
                    autoComplete="off"
                    spellCheck={false}
                    required={required}
                    disabled={disabled}
                    value={error ? manual?.text : formatLocal(value)}
                    aria-invalid={Boolean(error) || undefined}
                    aria-describedby={error ? id + "-error" : undefined}
                    onChange={(event) => {
                        const text = event.target.value;
                        const parsed = dateOnly ? parseDate(text) : parseLocal(text);
                        if (parsed === null) {
                            setManual({ value, text, error: dateOnly ? "Informe uma data válida no formato dd/MM/aaaa." : INVALID_DATE });
                        } else if (parsed && !inRange(parsed.slice(0, 10))) {
                            setManual({ value, text, error: "Informe uma data dentro do período permitido." });
                        } else {
                            commit(parsed);
                        }
                    }}
                />
                <div className={styles.actions}>
                    {!required && (value || error) && (
                        <button type="button" disabled={disabled} aria-label={"Limpar " + label} title="Limpar"
                            onClick={() => { commit(""); input.current?.focus(); }}>
                            <X size={15} />
                        </button>
                    )}
                    <Popover.Trigger type="button" disabled={disabled} aria-label={"Abrir calendário de " + label}
                        title="Abrir calendário">
                        <CalendarDays size={17} />
                    </Popover.Trigger>
                </div>
            </div>
            {error && <span id={id + "-error"} className={styles.error}>{error}</span>}
            {open && !disabled && (
                <Popover.Portal>
                    <Popover.Positioner className={styles.positioner} align="end" sideOffset={6} collisionPadding={10}
                        positionMethod="fixed">
                        <Calendar label={label} value={value} dateOnly={dateOnly} min={min} max={max} inRange={inRange}
                            onConfirm={(next) => { commit(next); setOpen(false); }} />
                    </Popover.Positioner>
                </Popover.Portal>
            )}
        </Popover.Root>
    );
}

function moveMonth(date: Date, amount: number): Date {
    const target = localDay(date.getFullYear(), date.getMonth() + amount, 1);
    if (target.getFullYear() < 1 || target.getFullYear() > 9999) return date;
    const end = localDay(target.getFullYear(), target.getMonth() + 1, 0).getDate();
    target.setDate(Math.min(date.getDate(), end));
    return target;
}

function Calendar({ label, value, dateOnly, min, max, inRange, onConfirm }: {
    label: string;
    value: string;
    dateOnly?: boolean;
    min?: string;
    max?: string;
    inRange: (day: string) => boolean;
    onConfirm: (value: string) => void;
}) {
    const [today] = useState(() => new Date());
    const [valueDay, initialTime] = value.split("T");
    const todayValue = dayValue(today);
    const fallback = min && todayValue < min ? min : max && todayValue > max ? max : todayValue;
    const initialDay = parseDate(formatLocal(valueDay)) || fallback;
    const [selected, setSelected] = useState(initialDay);
    const [cursor, setCursor] = useState(() => {
        const [year, month, day] = initialDay.split("-").map(Number);
        return localDay(year, month - 1, day);
    });
    const [hour, setHour] = useState(initialTime?.slice(0, 2) ?? pad(today.getHours()));
    const [minute, setMinute] = useState(initialTime?.slice(3, 5) ?? pad(today.getMinutes()));
    const [yearDraft, setYearDraft] = useState<string | null>(null);
    const dayButton = useRef<HTMLButtonElement>(null);
    const focusDay = useRef(false);
    const year = cursor.getFullYear();
    const month = cursor.getMonth();
    const first = localDay(year, month, 1).getDay();
    const count = localDay(year, month + 1, 0).getDate();
    const result = dateOnly ? selected : parseLocal(formatLocal(selected + "T" + hour + ":" + minute));
    const canConfirm = result && inRange(selected);

    useEffect(() => {
        if (!focusDay.current) return;
        focusDay.current = false;
        dayButton.current?.focus();
    }, [cursor]);

    function navigate(event: KeyboardEvent<HTMLButtonElement>) {
        const offset: Record<string, number> = {
            ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7,
            Home: -cursor.getDay(), End: 6 - cursor.getDay(),
        };
        let target: Date;
        if (event.key === "PageUp" || event.key === "PageDown") {
            target = moveMonth(cursor, (event.key === "PageUp" ? -1 : 1) * (event.shiftKey ? 12 : 1));
        } else if (Object.hasOwn(offset, event.key)) {
            target = localDay(year, month, cursor.getDate() + offset[event.key]);
        } else {
            return;
        }
        event.preventDefault();
        if (target === cursor || target.getFullYear() < 1 || target.getFullYear() > 9999) return;
        focusDay.current = true;
        setCursor(target);
    }

    function applyYear() {
        const next = Number(yearDraft);
        if (Number.isInteger(next) && next >= 1 && next <= 9999) {
            setCursor((date) => moveMonth(date, (next - date.getFullYear()) * 12));
        }
        setYearDraft(null);
    }

    return (
        <Popover.Popup className={styles.popup} aria-label={label} initialFocus={dayButton}>
            <div className={styles.navigation}>
                <button type="button" aria-label="Mês anterior" onClick={() => setCursor(moveMonth(cursor, -1))}>
                    <ChevronLeft size={18} />
                </button>
                <Select className={styles.dateSelect} aria-label="Mês" value={month} onValueChange={(choice) => setCursor(moveMonth(cursor, Number(choice) - month))}
                    options={Array.from({ length: 12 }, (_, index) => ({ value: index, label: months.format(localDay(2024, index, 1)) }))} />
                <input type="text" inputMode="numeric" maxLength={4} aria-label="Ano" value={yearDraft ?? year}
                    onChange={(event) => setYearDraft(event.target.value.replace(/[^0-9]/g, ""))}
                    onBlur={applyYear}
                    onKeyDown={(event) => { if (event.key === "Enter") { event.preventDefault(); applyYear(); } }} />
                <button type="button" aria-label="Próximo mês" onClick={() => setCursor(moveMonth(cursor, 1))}>
                    <ChevronRight size={18} />
                </button>
            </div>

            <div className={styles.calendar} role="group" aria-label={months.format(cursor) + " de " + year}>
                {weekdays.map((day) => <span key={day} aria-hidden="true">{day}</span>)}
                {Array.from({ length: first }, (_, i) => <span key={"empty-" + i} aria-hidden="true" />)}
                {Array.from({ length: count }, (_, i) => {
                    const day = i + 1;
                    const date = localDay(year, month, day);
                    const iso = dayValue(date);
                    const active = day === cursor.getDate();
                    return (
                        <button key={day} ref={active ? dayButton : undefined} type="button" tabIndex={active ? 0 : -1}
                            aria-label={dayLabel.format(date)} aria-current={iso === todayValue ? "date" : undefined}
                            aria-pressed={selected === iso} aria-disabled={!inRange(iso) || undefined}
                            onKeyDown={navigate} onClick={() => {
                                if (inRange(iso)) { setCursor(date); setSelected(iso); }
                            }}>
                            {day}
                        </button>
                    );
                })}
            </div>

            {!dateOnly && <div className={styles.time} role="group" aria-label="Horário">
                <label><span><Clock3 size={14} aria-hidden="true" /> Hora</span><Select className={styles.dateSelect} value={hour} onValueChange={(choice) => setHour(choice)}
                    options={Array.from({ length: 24 }, (_, n) => ({ value: pad(n), label: pad(n) }))} /></label>
                <label>Minuto<Select className={styles.dateSelect} value={minute} onValueChange={(choice) => setMinute(choice)}
                    options={Array.from({ length: 60 }, (_, n) => ({ value: pad(n), label: pad(n) }))} /></label>
            </div>}
            {!result && <p className={styles.error}>Esse horário não existe na data selecionada.</p>}

            <div className={styles.footer}>
                <button type="button" disabled={!inRange(todayValue)}
                    onClick={() => { setSelected(todayValue); setCursor(today); }}>
                    Hoje
                </button>
                <button type="button" className={styles.confirm} disabled={!canConfirm} onClick={() => canConfirm && onConfirm(result)}>
                    Confirmar
                </button>
            </div>
        </Popover.Popup>
    );
}
