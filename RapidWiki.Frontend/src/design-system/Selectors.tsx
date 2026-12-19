import { Select as BaseSelect } from "@base-ui/react/select";
import { Combobox as BaseCombobox } from "@base-ui/react/combobox";
import clsx from "clsx";
import { Check, ChevronDown, Search } from "lucide-react";
import { useState, type AriaAttributes, type CSSProperties, type ReactNode } from "react";
import controls from "./Controls.module.scss";
import styles from "./Selectors.module.scss";

interface Choice {
    value: string | number;
    label: string;
    description?: string;
    icon?: ReactNode;
    indicator?: ReactNode;
    disabled?: boolean;
}

interface ChoiceGroup {
    label: string;
    items: Choice[];
}

interface SelectorProps extends Pick<AriaAttributes, "aria-label" | "aria-labelledby" | "aria-describedby" | "aria-invalid"> {
    id?: string;
    name?: string;
    required?: boolean;
    disabled?: boolean;
    className?: string;
    style?: CSSProperties;
    title?: string;
    placeholder?: string;
    options: readonly (Choice | ChoiceGroup)[];
}

function usePopupContainer() {
    const [anchor, setAnchor] = useState<HTMLElement | null>(null);
    const boundary = anchor?.closest<HTMLElement>('dialog, [role="dialog"], [data-radix-popper-content-wrapper]')
        ?? anchor?.closest<HTMLElement>("[data-rw-theme]:not(html)");
    return { setAnchor, container: boundary ?? anchor?.ownerDocument.body };
}

function flatten(options: SelectorProps["options"]) {
    return options.flatMap(option => "items" in option ? option.items : [option]);
}

function ChoiceContent({ option }: { option: Choice }) {
    return (
        <>
            {option.icon && <span aria-hidden="true" className={styles.icon}>{option.icon}</span>}
            <span className={styles.itemText}>
                <span>{option.label}</span>
                {option.description && <small>{option.description}</small>}
            </span>
            {option.indicator}
        </>
    );
}

type SelectProps = SelectorProps & {
    value?: string | number;
    defaultValue?: string | number;
    onValueChange?: (value: string) => void;
};

function SelectItems({ options, required }: Pick<SelectorProps, "options" | "required">) {
    function item(option: Choice) {
        const value = String(option.value);
        return (
            <BaseSelect.Item key={value} value={value} label={option.label}
                disabled={option.disabled || (required && value === "")} className={styles.item}>
                <BaseSelect.ItemIndicator className={styles.check}><Check size={16} aria-hidden="true" /></BaseSelect.ItemIndicator>
                <BaseSelect.ItemText className={styles.option}><ChoiceContent option={option} /></BaseSelect.ItemText>
            </BaseSelect.Item>
        );
    }

    return options.map(option => "items" in option ? (
        <BaseSelect.Group key={option.label}>
            <BaseSelect.GroupLabel className={styles.groupLabel}>{option.label}</BaseSelect.GroupLabel>
            {option.items.map(item)}
        </BaseSelect.Group>
    ) : item(option));
}

function SelectPopup({ container, options, required }: Pick<SelectorProps, "options" | "required"> & {
    container?: HTMLElement;
}) {
    return (
        <BaseSelect.Portal container={container}>
            <BaseSelect.Positioner className={styles.positioner} alignItemWithTrigger={false}
                sideOffset={6} collisionPadding={8}>
                <BaseSelect.Popup className={styles.popup}>
                    <BaseSelect.List className={styles.list}>
                        <SelectItems options={options} required={required} />
                        {flatten(options).length === 0 && <p className={styles.empty}>Nenhuma opção disponível.</p>}
                    </BaseSelect.List>
                </BaseSelect.Popup>
            </BaseSelect.Positioner>
        </BaseSelect.Portal>
    );
}

function toSelectValue(value: string | number | undefined, emptyIsPlaceholder: boolean) {
    if (value === undefined) return undefined;
    return emptyIsPlaceholder && value === "" ? null : String(value);
}

export function Select({
    options, value, defaultValue, onValueChange, name, required, disabled, placeholder,
    className, ...triggerProps
}: SelectProps) {
    const { setAnchor, container } = usePopupContainer();
    const choices = flatten(options);
    const emptyOption = choices.find(option => option.value === "");
    const emptyIsPlaceholder = !!required || !emptyOption;
    return (
        <BaseSelect.Root items={choices.map(option => ({ value: String(option.value), label: option.label }))}
            name={name} required={required} disabled={disabled} modal={false}
            value={toSelectValue(value, emptyIsPlaceholder)} defaultValue={toSelectValue(defaultValue, emptyIsPlaceholder)}
            onValueChange={next => onValueChange?.(next ?? "")}>
            <BaseSelect.Trigger {...triggerProps} ref={setAnchor} className={clsx(controls.control, styles.trigger, className)}>
                <BaseSelect.Value className={styles.value} placeholder={placeholder ?? emptyOption?.label ?? "Selecione"} />
                <BaseSelect.Icon render={<ChevronDown size={16} aria-hidden="true" />} />
            </BaseSelect.Trigger>
            <SelectPopup container={container} options={options} required={required} />
        </BaseSelect.Root>
    );
}

export function MultiSelect({
    options, value, onValueChange, name, required, disabled, placeholder = "Selecione as opções",
    className, ...triggerProps
}: SelectorProps & { value: string[]; onValueChange: (value: string[]) => void }) {
    const { setAnchor, container } = usePopupContainer();
    const choices = flatten(options);
    return (
        <BaseSelect.Root multiple name={name} required={required} disabled={disabled} modal={false}
            value={value} onValueChange={onValueChange}>
            <BaseSelect.Trigger {...triggerProps} ref={setAnchor} className={clsx(controls.control, styles.trigger, className)}>
                <BaseSelect.Value className={clsx(styles.value, styles.multipleValue)}>
                    {value.length ? choices.filter(option => value.includes(String(option.value))).map(option =>
                        <span className={styles.chip} key={option.value}>{option.label}</span>) : placeholder}
                </BaseSelect.Value>
                <BaseSelect.Icon render={<ChevronDown size={16} aria-hidden="true" />} />
            </BaseSelect.Trigger>
            <SelectPopup container={container} options={options} />
        </BaseSelect.Root>
    );
}

export function Combobox({
    options, value, onValueChange, disabled, name, required, placeholder, className,
    searchValue, onSearchChange, ...inputProps
}: Omit<SelectorProps, "options"> & {
    options: readonly Choice[];
    searchValue?: string;
    onSearchChange?: (value: string) => void;
    value: string;
    onValueChange: (value: string) => void;
}) {
    const { setAnchor, container } = usePopupContainer();
    return (
        <BaseCombobox.Root items={options} value={options.find(option => String(option.value) === value) ?? null}
            name={name} disabled={disabled} required={required} autoHighlight
            inputValue={searchValue} onInputValueChange={onSearchChange} filter={searchValue === undefined ? undefined : null}
            itemToStringValue={option => String(option.value)} itemToStringLabel={option => option.label}
            onValueChange={option => onValueChange(option ? String(option.value) : "")}>
            <div className={styles.inputGroup}>
                <BaseCombobox.Input {...inputProps} ref={setAnchor} placeholder={placeholder}
                    className={clsx(controls.control, styles.comboInput, className)} />
                <BaseCombobox.Trigger className={styles.comboTrigger} aria-label="Mostrar opções">
                    <Search size={16} aria-hidden="true" />
                </BaseCombobox.Trigger>
            </div>
            <BaseCombobox.Portal container={container}>
                <BaseCombobox.Positioner className={styles.positioner} sideOffset={6} collisionPadding={8}>
                    <BaseCombobox.Popup className={styles.popup}>
                        <BaseCombobox.Empty className={styles.empty}>Nenhuma opção encontrada.</BaseCombobox.Empty>
                        <BaseCombobox.List className={styles.list}>
                            {(option: Choice) => (
                                <BaseCombobox.Item key={option.value} value={option} disabled={option.disabled} className={styles.item}>
                                    <BaseCombobox.ItemIndicator className={styles.check}><Check size={16} aria-hidden="true" /></BaseCombobox.ItemIndicator>
                                    <span className={styles.option}><ChoiceContent option={option} /></span>
                                </BaseCombobox.Item>
                            )}
                        </BaseCombobox.List>
                    </BaseCombobox.Popup>
                </BaseCombobox.Positioner>
            </BaseCombobox.Portal>
        </BaseCombobox.Root>
    );
}
