import { Checkbox, Field, Input, Textarea } from "@/design-system/Controls";
import type { Department } from "@/types/Department";
import type { MindMapDetails } from "@/types/MindMap";
import styles from "./MindMaps.module.css";

export function MindMapFields({ value, departments, onChange }: {
    value: MindMapDetails;
    departments: Department[];
    onChange: (details: MindMapDetails) => void;
}) {
    return (
        <div className={styles.fields}>
            <Field label="Título" required>
                {props => <Input {...props} name="titulo" maxLength={200} value={value.titulo}
                    onChange={event => onChange({ ...value, titulo: event.target.value })} />}
            </Field>
            <Field label="Descrição">
                {props => <Textarea {...props} name="descricao" maxLength={2000} value={value.descricao}
                    onChange={event => onChange({ ...value, descricao: event.target.value })} />}
            </Field>
            <fieldset>
                <legend>Departamentos</legend>
                {departments.length ? (
                    <div className={styles.departmentList}>
                        {departments.map(department => {
                            const selected = value.departamentosIds.includes(department.id);
                            return <Checkbox key={department.id} checked={selected}
                                    disabled={!selected && value.departamentosIds.length >= 32}
                                    onChange={() => onChange({
                                        ...value,
                                        departamentosIds: selected
                                            ? value.departamentosIds.filter(id => id !== department.id)
                                            : [...value.departamentosIds, department.id],
                                    })}>
                                {department.name}
                            </Checkbox>;
                        })}
                    </div>
                ) : <p>Nenhum departamento disponível.</p>}
            </fieldset>
        </div>
    );
}
