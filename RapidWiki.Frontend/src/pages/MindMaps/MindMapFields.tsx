import { MultiSelect } from "@/design-system/Selectors";
import { Field, Input, Textarea } from "@/design-system/Controls";
import type { Department } from "@/types/Department";
import type { MindMapDetails } from "@/types/MindMap";
import styles from "./MindMaps.module.css";

export function MindMapFields({ value, departments, onChange, onTextBlur }: {
    value: MindMapDetails;
    departments: Department[];
    onChange: (details: MindMapDetails, typing?: boolean) => void;
    onTextBlur?: () => void;
}) {
    return (
        <div className={styles.fields}>
            <Field label="Título" required>
                {props => <Input {...props} name="titulo" maxLength={200} value={value.titulo}
                    onChange={event => onChange({ ...value, titulo: event.target.value }, true)}
                    onBlur={onTextBlur} />}
            </Field>
            <Field label="Descrição">
                {props => <Textarea {...props} name="descricao" maxLength={2000} value={value.descricao}
                    onChange={event => onChange({ ...value, descricao: event.target.value }, true)}
                    onBlur={onTextBlur} />}
            </Field>
            <Field label="Departamentos" required>
                {props => <MultiSelect {...props} placeholder="Selecione um ou mais departamentos" value={value.departamentosIds}
                    options={departments.map(department => ({
                        value: department.id,
                        label: department.name,
                        disabled: value.departamentosIds.length >= 32 && !value.departamentosIds.includes(department.id),
                    }))}
                    onValueChange={departamentosIds => onChange({ ...value, departamentosIds })} />}
            </Field>
        </div>
    );
}
