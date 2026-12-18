import clsx from "clsx";
import { ChevronDown, LoaderCircle } from "lucide-react";
import { useId, type ComponentPropsWithRef, type ReactNode } from "react";
import { Link, type LinkProps } from "react-router";
import styles from "./Controls.module.scss";

export type ButtonVariant = "primary" | "secondary" | "ghost" | "danger";

type ButtonProps = ComponentPropsWithRef<"button"> & {
    variant?: ButtonVariant;
    loading?: boolean;
    iconOnly?: boolean;
};

export function Button({
    variant = "secondary", loading = false, iconOnly = false, className, children,
    type = "button", onClick, "aria-disabled": ariaDisabled, ...props
}: ButtonProps) {
    return (
        <button
            {...props}
            type={type}
            aria-disabled={loading || ariaDisabled}
            aria-busy={loading || undefined}
            className={clsx(styles.button, styles[variant], iconOnly && styles.iconOnly, className)}
            onClick={event => {
                if (loading || ariaDisabled === true || ariaDisabled === "true") {
                    event.preventDefault();
                    return;
                }
                onClick?.(event);
            }}
        >
            {loading && <LoaderCircle aria-hidden="true" className={styles.spinner} size={16} />}
            {children}
        </button>
    );
}

export function ButtonLink({ variant = "secondary", className, ...props }: LinkProps & { variant?: ButtonVariant }) {
    return <Link {...props} className={clsx(styles.button, styles[variant], className)} />;
}

interface FieldControlProps {
    id: string;
    required?: boolean;
    "aria-invalid"?: true;
    "aria-describedby"?: string;
}

interface FieldProps {
    id?: string;
    label: string;
    hint?: string;
    error?: string;
    required?: boolean;
    children: (props: FieldControlProps) => ReactNode;
}

export function Field({ id, label, hint, error, required, children }: FieldProps) {
    const generatedId = useId();
    const fieldId = id ?? generatedId;
    const hintId = hint ? fieldId + "-hint" : undefined;
    const errorId = error ? fieldId + "-error" : undefined;
    return (
        <div className={styles.field}>
            <label className={styles.label} htmlFor={fieldId}>
                {label}{required && <span aria-hidden="true"> *</span>}
            </label>
            {children({
                id: fieldId,
                required,
                "aria-invalid": error ? true : undefined,
                "aria-describedby": [errorId, hintId].filter(Boolean).join(" ") || undefined,
            })}
            {error && <p id={errorId} className={styles.error}>{error}</p>}
            {hint && <p id={hintId} className={styles.hint}>{hint}</p>}
        </div>
    );
}

export function Input({ className, ...props }: ComponentPropsWithRef<"input">) {
    return <input {...props} className={clsx(styles.control, className)} />;
}

export function Textarea({ className, rows = 3, ...props }: ComponentPropsWithRef<"textarea">) {
    return <textarea {...props} rows={rows} className={clsx(styles.control, styles.textarea, className)} />;
}

export function Select({ className, ...props }: ComponentPropsWithRef<"select">) {
    return (
        <span className={styles.select}>
            <select {...props} className={clsx(styles.control, className)} />
            <ChevronDown aria-hidden="true" size={16} />
        </span>
    );
}

export function Checkbox({ children, ...props }: Omit<ComponentPropsWithRef<"input">, "type"> & { children: ReactNode }) {
    return (
        <label className={styles.checkbox}>
            <input {...props} type="checkbox" />
            <span>{children}</span>
        </label>
    );
}
