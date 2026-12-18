import { Navigate, useLocation, useSearchParams } from "react-router";
import { Dialog } from "@base-ui/react/dialog";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, ButtonLink, Checkbox, Field, Input, Select } from "@/design-system/Controls";
import { DataTable, Pagination } from "@/design-system/DataTable";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
import { ConfirmDialog } from "@/design-system/Overlays";
import { listPage, withListPage } from "@/routes/contentNavigation";
import { useAuth } from "@/hooks/useAuth";
import { listRoles } from "@/services/roleService";
import { RoleManagement } from "./RoleManagement";
import { NoticeCategories } from "./NoticeCategories";
import { useToast } from "@/contexts/ToastContext";
import { getOperationError } from "@/api/operationError";
import {
    useCallback,
    useEffect,
    useMemo,
    useRef,
    useState,
} from "react";

import {
    Building2,
    Check,
    Circle,
    Eye,
    EyeOff,
    Pencil,
    Plus,
    Trash2,
    UserCheck,
    UserPlus,
    UserX,
} from "lucide-react";

import {
    createDepartment,
    deleteDepartment,
    getDepartments,
    updateDepartment,
} from "@/services/departmentService";

import {
    createUser,
    getCreateUserFieldErrors,
    getPasswordPolicy,
    getUsers,
    PHONE_MAX_LENGTH,
    updateUser,
    updateUserStatus,
    type CreateUserFieldErrors,
    type PasswordPolicy,
} from "@/services/userService";

import type {
    Department,
} from "@/types/Department";

import type {
    AdminUser,
    UserRole,
} from "@/types/AdminUser";

import styles from "./Admin.module.css";


type AdminTab =
    | "users"
    | "departments"
    | "communication"
    | "identity";


interface UserForm {
    id?: string;

    name: string;
    email: string;
    phone: string;
    password: string;

    role: UserRole;

    manager: boolean;

    departmentIds: string[];
}


interface DepartmentForm {
    id?: string;
    name: string;
}


const EMPTY_USER_FORM: UserForm = {
    name: "",
    email: "",
    phone: "",
    password: "",
    role: "User",
    manager: false,
    departmentIds: [],
};


const EMPTY_DEPARTMENT_FORM: DepartmentForm = {
    name: "",
};

function getPasswordRequirements(policy: PasswordPolicy, password: string) {
    return [
        { enabled: policy.requiredLength > 0, label: `Pelo menos ${policy.requiredLength} caracteres`,
            met: password.length >= policy.requiredLength },
        { enabled: policy.requireUppercase, label: "Uma letra maiúscula (A–Z)", met: /[A-Z]/.test(password) },
        { enabled: policy.requireLowercase, label: "Uma letra minúscula (a–z)", met: /[a-z]/.test(password) },
        { enabled: policy.requireDigit, label: "Um número (0–9)", met: /[0-9]/.test(password) },
        { enabled: policy.requireNonAlphanumeric, label: "Um caractere especial (como ! ou @)",
            met: /[^A-Za-z0-9]/.test(password) },
        // O Identity conta unidades UTF-16, inclusive ao medir caracteres distintos.
        { enabled: policy.requiredUniqueChars > 1, label: `Pelo menos ${policy.requiredUniqueChars} caracteres diferentes`,
            met: new Set(password.split("")).size >= policy.requiredUniqueChars },
    ].filter(requirement => requirement.enabled);
}

function UserFieldError({ id, message }: { id: string; message?: string }) {
    return message ? <span className={styles.fieldError} id={id}>{message}</span> : null;
}

export function Admin() {
    const { can } = useAuth();
    return can("administracao.listar-usuarios") ? <AdminContent /> : <Navigate to="/" replace />;
}

function AdminContent() {
    const { can, hasRole } = useAuth();
    const canManageNoticeCategories = can("administracao.gerenciar-categorias-avisos");
    const notify = useToast();
    const { theme } = useTheme();
    const location = useLocation();
    const [params, setParams] = useSearchParams();
    const [portal, setPortal] = useState<HTMLDivElement | null>(null);
    const acionador = useRef<HTMLElement | null>(null);
    const titulo = useRef<HTMLHeadingElement>(null);
    const listaUsuarioRequest = useRef(0);
    const [usersAttempt, setUsersAttempt] = useState(0);
    const [loadedQuery, setLoadedQuery] = useState<string>();
    const [usersLoadError, setUsersLoadError] = useState("");
    const [departmentLoadError, setDepartmentLoadError] = useState("");
    const [departmentAttempt, setDepartmentAttempt] = useState(0);
    const [processing, setProcessing] = useState(false);
    const actionPending = useRef(false);
    const [access, setAccess] = useState<Awaited<ReturnType<typeof listRoles>>>();
    const [accessError, setAccessError] = useState(false);
    const [accessAttempt, setAccessAttempt] = useState(0);

    useEffect(() => {
        const request = new AbortController();
        void listRoles(request.signal).then(data => {
            if (!request.signal.aborted) setAccess(data);
        }).catch(() => {
            if (!request.signal.aborted) setAccessError(true);
        });
        return () => request.abort();
    }, [accessAttempt]);
    const [userFieldErrors, setUserFieldErrors] = useState<CreateUserFieldErrors>({});
    const [passwordVisible, setPasswordVisible] = useState(false);
    const [passwordPolicy, setPasswordPolicy] = useState<PasswordPolicy | null>();
    const [passwordPolicyAttempt, setPasswordPolicyAttempt] = useState(0);
    const tab = params.get("aba");
    const activeTab: AdminTab = tab === "departments" || tab === "identity" ||
        (tab === "communication" && canManageNoticeCategories) ? tab : "users";
    const page = listPage(params);
    const userSearch = params.get("q") ?? "";
    const pendingQuery = JSON.stringify([page, userSearch, usersAttempt]);
    const search = activeTab === "departments" ? params.get("departamento") ?? "" : userSearch;

    function setPage(value: number) {
        setParams(previous => withListPage(previous, value));
    }

    function setActiveTab(value: AdminTab) {
        setParams(previous => {
            const next = new URLSearchParams(previous);
            if (value === "users") next.delete("aba");
            else next.set("aba", value);
            return next;
        });
    }

    const [users, setUsers] =
        useState<AdminUser[]>([]);


    const [
        departments,
        setDepartments,
    ] = useState<Department[]>([]);


    const [
        loadingUsers,
        setLoadingUsers,
    ] = useState(true);


    const [
        loadingDepartments,
        setLoadingDepartments,
    ] = useState(true);


    const [
        savingUser,
        setSavingUser,
    ] = useState(false);


    const [
        savingDepartment,
        setSavingDepartment,
    ] = useState(false);


    const [
        totalPages,
        setTotalPages,
    ] = useState(1);


    const [
        totalItems,
        setTotalItems,
    ] = useState(0);


    const [
        userError,
        setUserError,
    ] = useState("");


    const [
        departmentError,
        setDepartmentError,
    ] = useState("");


    const [
        userModalOpen,
        setUserModalOpen,
    ] = useState(false);


    const [
        departmentModalOpen,
        setDepartmentModalOpen,
    ] = useState(false);


    const [
        userForm,
        setUserForm,
    ] = useState<UserForm>(
        EMPTY_USER_FORM
    );


    const [
        departmentForm,
        setDepartmentForm,
    ] = useState<DepartmentForm>(
        EMPTY_DEPARTMENT_FORM
    );


    useEffect(() => {
        const controller = new AbortController();
        void getDepartments(controller.signal).then(data => {
            if (!controller.signal.aborted) {
                setDepartments(data);
                setDepartmentLoadError("");
            }
        }).catch(error => {
            if (!controller.signal.aborted) {
                setDepartmentLoadError(getOperationError(error, "Não foi possível carregar os departamentos.") ?? "");
            }
        }).finally(() => {
            if (!controller.signal.aborted) setLoadingDepartments(false);
        });
        return () => controller.abort();
    }, [departmentAttempt]);

    const loadUsers = useCallback(async (targetPage: number, targetSearch: string, query: string) => {
        const request = ++listaUsuarioRequest.current;
        setLoadingUsers(true);
        setUsersLoadError("");
        try {
            const result = await getUsers(targetPage, targetSearch);
            if (request !== listaUsuarioRequest.current) return;
            setUsers(result.items);
            setTotalPages(result.totalPages);
            setTotalItems(result.totalItems);
        } catch (error) {
            if (request === listaUsuarioRequest.current) {
                setUsersLoadError(getOperationError(error, "Não foi possível carregar os usuários.") ?? "");
            }
        } finally {
            if (request === listaUsuarioRequest.current) {
                setLoadedQuery(query);
                setLoadingUsers(false);
            }
        }
    }, []);

    useEffect(() => {
        if (activeTab !== "users") return;
        const timeout = window.setTimeout(() => void loadUsers(page, userSearch, pendingQuery), 300);
        return () => {
            window.clearTimeout(timeout);
            listaUsuarioRequest.current += 1;
        };
    }, [activeTab, loadUsers, page, userSearch, pendingQuery]);

    const filteredDepartments =
        useMemo(() => {
            const term =
                search
                    .trim()
                    .toLowerCase();

            if (!term) {
                return departments;
            }

            return departments.filter(
                (department) =>
                    department.name
                        .toLowerCase()
                        .includes(term)
            );
        }, [
            departments,
            search,
        ]);


    function handleSearchChange(value: string) {
        setParams(previous => {
            const next = new URLSearchParams(previous);
            const key = activeTab === "departments" ? "departamento" : "q";
            if (value) next.set(key, value);
            else next.delete(key);
            if (activeTab === "users") next.delete("page");
            return next;
        }, { replace: true });
    }

    function rememberTrigger() {
        acionador.current = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    }

    const creatingUser = userModalOpen && !userForm.id;
    const passwordRequirements = passwordPolicy ? getPasswordRequirements(passwordPolicy, userForm.password) : [];

    useEffect(() => {
        if (!creatingUser) return;

        const request = new AbortController();
        void getPasswordPolicy(request.signal)
            .then(policy => {
                if (!request.signal.aborted) setPasswordPolicy(policy);
            })
            .catch(() => {
                if (!request.signal.aborted) setPasswordPolicy(null);
            });
        return () => request.abort();
    }, [creatingUser, passwordPolicyAttempt]);

    function openCreateUser() {
        rememberTrigger();
        setUserForm({
            ...EMPTY_USER_FORM,
            departmentIds: [],
        });

        setUserError("");
        setUserFieldErrors({});
        setPasswordVisible(false);
        setPasswordPolicy(undefined);

        setUserModalOpen(true);
    }


    function openEditUser(
        user: AdminUser
    ) {
        rememberTrigger();
        setUserForm({
            id:
                user.id,

            name:
                user.name,

            email:
                user.email,

            phone:
                user.phone,

            password:
                "",

            role:
                user.role,

            manager:
                user.manager,

            departmentIds:
                user.departments.map(
                    (department) =>
                        department.id
                ),
        });

        setUserError("");
        setUserFieldErrors({});

        setUserModalOpen(true);
    }


    function clearUserFieldError(field: keyof CreateUserFieldErrors) {
        setUserFieldErrors(current => {
            if (!current[field]) return current;
            const next = { ...current };
            delete next[field];
            return next;
        });
    }

    function updateUserField<Field extends keyof CreateUserFieldErrors>(field: Field, value: UserForm[Field]) {
        setUserForm(current => ({ ...current, [field]: value }));
        clearUserFieldError(field);
    }

    function toggleDepartment(
        departmentId: string
    ) {
        clearUserFieldError("departmentIds");
        setUserForm(
            (current) => {
                const exists =
                    current.departmentIds.includes(
                        departmentId
                    );

                return {
                    ...current,

                    departmentIds:
                        exists
                            ? current.departmentIds.filter(
                                  (id) =>
                                      id !==
                                      departmentId
                              )
                            : [
                                  ...current.departmentIds,
                                  departmentId,
                              ],
                };
            }
        );
    }


    async function handleSaveUser(form: HTMLFormElement) {
        if (savingUser) return;
        if (!userForm.id) {
            if (!passwordPolicy) return;

            const errors: CreateUserFieldErrors = {};
            const emailInput = form.elements.namedItem("email");
            if (!userForm.name.trim()) errors.name = "Informe o nome do usuário.";
            if (!userForm.email.trim() || (emailInput instanceof HTMLInputElement && emailInput.validity.typeMismatch))
                errors.email = "Informe um e-mail válido.";
            // Ao contrário de \s no JavaScript, o Identity considera U+0085 espaço e U+FEFF conteúdo.
            if (!/[^\s\u0085]/u.test(userForm.password) && !userForm.password.includes("\uFEFF"))
                errors.password = "Informe a senha inicial.";
            else if (passwordRequirements.some(requirement => !requirement.met))
                errors.password = "Atenda aos requisitos da senha indicados abaixo.";
            if (!userForm.departmentIds.length) errors.departmentIds = "Selecione pelo menos um departamento.";

            setUserFieldErrors(errors);
            if (Object.keys(errors).length) {
                notify({ type: "error", message: "Revise os campos destacados para criar o usuário." });
                const first = Object.keys(errors)[0];
                if (first === "departmentIds") form.querySelector<HTMLInputElement>('[name="departmentIds"]')?.focus();
                else if (first) form.querySelector<HTMLElement>(`[name="${first}"]`)?.focus();
                return;
            }
        } else if (
            !userForm.name.trim() ||
            !userForm.email.trim()
        ) {
            setUserError(
                "Preencha nome e e-mail."
            );

            return;
        }


        if (
            userForm.departmentIds
                .length === 0
        ) {
            setUserError(
                "Selecione pelo menos um departamento."
            );

            return;
        }


        setSavingUser(true);
        setUserError("");


        try {
            if (userForm.id) {
                await updateUser({
                    id:
                        userForm.id,

                    name:
                        userForm.name.trim(),

                    email:
                        userForm.email.trim(),

                    phone:
                        userForm.phone.trim(),

                    role:
                        userForm.role,

                    manager:
                        userForm.manager,

                    departmentIds:
                        userForm.departmentIds,
                });


                notify({ type: "success", message: "Usuário atualizado com sucesso." });
                setUsersAttempt(value => value + 1);
            } else {
                await createUser({
                    name:
                        userForm.name.trim(),

                    email:
                        userForm.email.trim(),

                    phone:
                        userForm.phone.trim(),

                    password:
                        userForm.password,

                    role:
                        userForm.role,

                    manager:
                        userForm.manager,

                    departmentIds:
                        userForm.departmentIds,
                });


                notify({ type: "success", message: "Usuário criado com sucesso." });
                if (page > 1) setPage(1);
                else setUsersAttempt(value => value + 1);
            }


            setUserModalOpen(
                false
            );
        } catch (error) {
            if (!userForm.id) {
                const errors = getCreateUserFieldErrors(error);
                if (Object.keys(errors).length) {
                    setUserFieldErrors(errors);
                    notify({ type: "error", message: "Revise os campos destacados para criar o usuário." });
                    return;
                }
            }
            const message = getOperationError(
                error,
                userForm.id ? "Não foi possível atualizar o usuário." : "Não foi possível criar o usuário.",
            );
            if (message) {
                setUserError(message);
                notify({ type: "error", message });
            }
        } finally {
            setSavingUser(false);
        }
    }


    async function handleUpdateUserStatus(
        user: AdminUser
    ) {
        const action = user.active
            ? "desativar"
            : "ativar";

        if (actionPending.current) return;
        actionPending.current = true;
        setProcessing(true);
        try {
            await updateUserStatus(
                user.id,
                !user.active
            );
            notify({
                type: "success",
                message: user.active ? "Usuário desativado com sucesso." : "Usuário ativado com sucesso.",
            });

            setUsersAttempt(value => value + 1);
        } catch (error) {
            const message = getOperationError(error, `Não foi possível ${action} o usuário.`);
            if (message) notify({ type: "error", message });
        } finally {
            actionPending.current = false;
            setProcessing(false);
        }
    }


    function openCreateDepartment() {
        rememberTrigger();
        setDepartmentForm(
            EMPTY_DEPARTMENT_FORM
        );

        setDepartmentError("");

        setDepartmentModalOpen(
            true
        );
    }


    function openEditDepartment(
        department: Department
    ) {
        rememberTrigger();
        setDepartmentForm({
            id:
                department.id,

            name:
                department.name,
        });

        setDepartmentError("");

        setDepartmentModalOpen(
            true
        );
    }


    function retryDepartments() {
        setLoadingDepartments(true);
        setDepartmentAttempt(value => value + 1);
    }

    async function refreshDepartments() {
        try {
            setDepartments(await getDepartments());
        } catch (error) {
            const message = getOperationError(error, "Não foi possível atualizar a lista de departamentos.");
            if (message) notify({ type: "warning", message });
        }
    }

    async function handleSaveDepartment() {
        if (savingDepartment) return;
        const name =
            departmentForm.name.trim();


        if (!name) {
            setDepartmentError(
                "Informe o nome do departamento."
            );

            return;
        }


        setSavingDepartment(true);

        setDepartmentError("");


        try {
            if (departmentForm.id) {
                await updateDepartment(
                    departmentForm.id,
                    name
                );
            } else {
                await createDepartment(
                    name
                );
            }


            notify({
                type: "success",
                message: departmentForm.id
                    ? "Departamento atualizado com sucesso."
                    : "Departamento criado com sucesso.",
            });


            setDepartmentModalOpen(false);
            await refreshDepartments();
        } catch (error) {
            const message = getOperationError(
                error,
                departmentForm.id
                    ? "Não foi possível atualizar o departamento."
                    : "Não foi possível criar o departamento.",
            );
            if (message) {
                setDepartmentError(message);
                notify({ type: "error", message });
            }
        } finally {
            setSavingDepartment(
                false
            );
        }
    }


    async function handleDeleteDepartment(
        department: Department
    ) {
        if (actionPending.current) return;
        actionPending.current = true;
        setProcessing(true);
        try {
            await deleteDepartment(
                department.id
            );


            notify({ type: "success", message: "Departamento excluído com sucesso." });
            await refreshDepartments();
        } catch (error) {
            const message = getOperationError(error, "Não foi possível excluir o departamento.");
            if (message) notify({ type: "error", message });
        } finally {
            actionPending.current = false;
            setProcessing(false);
        }
    }


    const adminOrigin = { adminOrigin: "/admin" + location.search + location.hash };

    return (
        <div className={styles.page} data-rw-theme={theme} ref={setPortal}>
            <header className={styles.header}>
                <h1 tabIndex={-1} ref={titulo}>Administração</h1>
            </header>
            <nav className={styles.tabs} aria-label="Áreas administrativas">
                <Button variant="ghost" aria-pressed={activeTab === "users"} onClick={() => setActiveTab("users")}>Usuários</Button>
                <Button variant="ghost" aria-pressed={activeTab === "departments"} onClick={() => setActiveTab("departments")}>Departamentos</Button>
                <Button variant="ghost" aria-pressed={activeTab === "identity"} onClick={() => setActiveTab("identity")}>Cargos e permissões</Button>
                {canManageNoticeCategories && <Button variant="ghost" aria-pressed={activeTab === "communication"}
                    onClick={() => setActiveTab("communication")}>Categorias de avisos</Button>}
                {(can("administracao.gerenciar-ambientes-gmud") || can("administracao.gerenciar-impactos-gmud")) &&
                    <ButtonLink variant="ghost" to="/admin/gmud" state={adminOrigin}>Catálogos de GMUD</ButtonLink>}
                {hasRole("Admin") && <ButtonLink variant="ghost" to="/admin/saude-api" state={adminOrigin}>Saúde da API</ButtonLink>}
            </nav>

            {activeTab === "identity" && <>
                {accessError && <Callout tone="danger" role="alert" title="Não foi possível carregar os cargos.">
                    <Button onClick={() => { setAccessError(false); setAccessAttempt(value => value + 1); }}>Tentar novamente</Button>
                </Callout>}
                {access ? <RoleManagement {...access} onChange={setAccess} /> : !accessError && <p role="status">Carregando cargos…</p>}
            </>}
            {activeTab === "communication" && canManageNoticeCategories && <NoticeCategories />}

            {(activeTab === "users" || activeTab === "departments") && <div className={styles.toolbar}>
                <Field label={activeTab === "users" ? "Buscar usuários" : "Buscar departamentos"}>
                    {props => <Input {...props} type="search" value={search} onChange={event => handleSearchChange(event.target.value)} />}
                </Field>
                {search && <Button variant="ghost" onClick={() => handleSearchChange("")}>Limpar busca</Button>}
                {activeTab === "users" ? <Button variant="primary" onClick={openCreateUser}>
                    <UserPlus size={17} aria-hidden="true" /> Novo usuário
                </Button> : <Button variant="primary" onClick={openCreateDepartment}>
                    <Plus size={17} aria-hidden="true" /> Novo departamento
                </Button>}
            </div>}

            {activeTab === "users" && <>
                {loadingUsers || loadedQuery !== pendingQuery ? <p role="status">Carregando usuários…</p> :
                    usersLoadError ? <Callout tone="danger" role="alert" title={usersLoadError}>
                        <Button onClick={() => setUsersAttempt(value => value + 1)}>Tentar novamente</Button>
                    </Callout> : users.length === 0 ? <EmptyState title="Nenhum usuário encontrado"
                        description={search ? "Experimente outro nome na busca." : "Os usuários cadastrados aparecem aqui."} /> :
                    <>
                        <p role="status" className={styles.hint}>{totalItems} usuário(s)</p>
                        <DataTable caption="Usuários cadastrados">
                            <thead><tr><th scope="col">Usuário</th><th scope="col">Cargo e situação</th>
                                <th scope="col">Departamentos</th><th scope="col">Ações</th></tr></thead>
                            <tbody>{users.map(user => <tr key={user.id}>
                                <th scope="row"><strong>{user.name}</strong><span className={styles.hint}>{user.email}</span></th>
                                <td><div className={styles.badges}>
                                    <Badge>{user.role === "User" ? "Leitor" : user.role}</Badge>
                                    <Badge tone={user.active ? "success" : "neutral"}>{user.active ? "Ativo" : "Inativo"}</Badge>
                                    {user.manager && <Badge tone="info">Gerente</Badge>}
                                </div></td>
                                <td>{user.departments.length ? user.departments.map(item => item.name).join(", ") : "Nenhum"}</td>
                                <td><div className={styles.actions}>
                                    <Button onClick={() => openEditUser(user)} aria-label={`Editar ${user.name}`}>
                                        <Pencil size={15} aria-hidden="true" /> Editar
                                    </Button>
                                    <ConfirmDialog container={portal} variant={user.active ? "danger" : "primary"}
                                        title={user.active ? "Desativar usuário?" : "Ativar usuário?"}
                                        description={user.active ? `“${user.name}” perderá o acesso à RapidWiki.` : `“${user.name}” poderá acessar a RapidWiki com suas permissões atuais.`}
                                        confirmLabel={user.active ? "Desativar usuário" : "Ativar usuário"}
                                        trigger={<Button variant="ghost" disabled={processing}
                                            aria-label={`${user.active ? "Desativar" : "Ativar"} ${user.name}`}>
                                            {user.active ? <UserX size={15} aria-hidden="true" /> : <UserCheck size={15} aria-hidden="true" />}
                                            {user.active ? "Desativar" : "Ativar"}
                                        </Button>}
                                        onConfirm={() => void handleUpdateUserStatus(user)} />
                                </div></td>
                            </tr>)}</tbody>
                        </DataTable>
                    </>}
                {!usersLoadError && (page > 1 || totalPages > 1) && <Pagination
                    label="Páginas de usuários" page={page} totalPages={Math.max(totalPages, 1)} onChange={setPage} />}
            </>}

            {activeTab === "departments" && (
                loadingDepartments ? <p role="status">Carregando departamentos…</p> :
                    departmentLoadError ? <Callout tone="danger" role="alert" title={departmentLoadError}>
                        <Button onClick={retryDepartments}>Tentar novamente</Button>
                    </Callout> : filteredDepartments.length === 0 ? <EmptyState title="Nenhum departamento encontrado"
                        description={search ? "Experimente outro nome na busca." : "Os departamentos cadastrados aparecem aqui."} /> :
                        <ul className={styles.categoryList}>
                            {filteredDepartments.map(department => <li key={department.id} className={styles.categoryRow}>
                                <strong><Building2 size={17} aria-hidden="true" /> {department.name}</strong>
                                <div className={styles.actions}>
                                    <Button onClick={() => openEditDepartment(department)} aria-label={`Editar ${department.name}`}>
                                        <Pencil size={15} aria-hidden="true" /> Editar
                                    </Button>
                                    <ConfirmDialog container={portal} variant="danger" title="Excluir departamento?"
                                        description={`Confirme a exclusão de “${department.name}”.`}
                                        confirmLabel="Excluir departamento"
                                        trigger={<Button variant="ghost" disabled={processing} aria-label={`Excluir ${department.name}`}>
                                            <Trash2 size={15} aria-hidden="true" /> Excluir
                                        </Button>}
                                        onConfirm={() => { titulo.current?.focus(); void handleDeleteDepartment(department); }} />
                                </div>
                            </li>)}
                        </ul>
            )}

            <Dialog.Root open={userModalOpen} onOpenChange={open => { if (!savingUser) setUserModalOpen(open); }}>
                <Dialog.Portal container={portal}>
                    <Dialog.Backdrop className={styles.backdrop} />
                    <Dialog.Popup className={styles.dialog} finalFocus={() => acionador.current?.isConnected ? acionador.current : titulo.current}>
                        <Dialog.Title>{userForm.id ? "Editar usuário" : "Novo usuário"}</Dialog.Title>
                        <Dialog.Description>Configure os dados, o cargo e os departamentos do usuário.</Dialog.Description>
                        <form className={styles.form} noValidate onSubmit={event => {
                            event.preventDefault();
                            void handleSaveUser(event.currentTarget);
                        }}>
                        <fieldset className={styles.formFields} disabled={savingUser}>
                            <div className={styles.label}>
                                <label htmlFor="admin-user-name">Nome</label>
                                <Input id="admin-user-name" name="name" autoComplete="off" required
                                    value={userForm.name}
                                    onChange={event => updateUserField("name", event.target.value)}
                                    placeholder="Nome do usuário"
                                    aria-invalid={Boolean(userFieldErrors.name)}
                                    aria-describedby={userFieldErrors.name ? "new-user-name-error" : undefined}
                                />
                                <UserFieldError id="new-user-name-error" message={userFieldErrors.name} />
                            </div>

                            <div className={styles.label}>
                                <label htmlFor="admin-user-email">E-mail</label>
                                <Input id="admin-user-email" name="email" type="email" autoComplete="off" required
                                    value={userForm.email}
                                    onChange={event => updateUserField("email", event.target.value)}
                                    placeholder="usuario@empresa.com"
                                    aria-invalid={Boolean(userFieldErrors.email)}
                                    aria-describedby={userFieldErrors.email ? "new-user-email-error" : undefined}
                                />
                                <UserFieldError id="new-user-email-error" message={userFieldErrors.email} />
                            </div>

                            <div className={styles.label}>
                                <label htmlFor="admin-user-phone">Telefone (opcional)</label>
                                <Input id="admin-user-phone" name="phone" type="tel" autoComplete="off"
                                    maxLength={PHONE_MAX_LENGTH}
                                    value={userForm.phone}
                                    onChange={event => updateUserField("phone", event.target.value)}
                                    placeholder="(00) 00000-0000"
                                    aria-invalid={Boolean(userFieldErrors.phone)}
                                    aria-describedby={userFieldErrors.phone ? "new-user-phone-error" : undefined}
                                />
                                <UserFieldError id="new-user-phone-error" message={userFieldErrors.phone} />
                            </div>

                            {!userForm.id && (
                                <div className={styles.passwordField}>
                                    <label className={styles.label} htmlFor="new-user-password">Senha</label>
                                    <div className={styles.passwordInput}>
                                        <Input id="new-user-password" name="password"
                                            type={passwordVisible ? "text" : "password"} autoComplete="new-password" required
                                            value={userForm.password}
                                            onChange={event => updateUserField("password", event.target.value)}
                                            placeholder="Senha inicial"
                                            aria-invalid={Boolean(userFieldErrors.password)}
                                            aria-describedby={userFieldErrors.password
                                                ? "new-user-password-error new-user-password-requirements"
                                                : "new-user-password-requirements"}
                                        />
                                        <Button type="button" variant="ghost" iconOnly
                                            onClick={() => setPasswordVisible(visible => !visible)}
                                            aria-label={passwordVisible ? "Ocultar senha" : "Mostrar senha"}
                                            aria-controls="new-user-password">
                                            {passwordVisible ? <EyeOff size={17} aria-hidden="true" /> : <Eye size={17} aria-hidden="true" />}
                                        </Button>
                                    </div>
                                    <UserFieldError id="new-user-password-error" message={userFieldErrors.password} />
                                    <div className={styles.passwordRequirements} id="new-user-password-requirements">
                                        {passwordPolicy === undefined && <span role="status">Carregando requisitos da senha…</span>}
                                        {passwordPolicy === null && (
                                            <div>
                                                Não foi possível carregar os requisitos da senha.{" "}
                                                <Button type="button" variant="ghost" onClick={() => {
                                                    setPasswordPolicy(undefined);
                                                    setPasswordPolicyAttempt(attempt => attempt + 1);
                                                }}>Tentar novamente</Button>
                                            </div>
                                        )}
                                        {passwordRequirements.length > 0 && (
                                            <ul aria-label="Requisitos da senha">
                                                {passwordRequirements.map(({ label, met }) => (
                                                    <li key={label} data-met={met}>
                                                        {met ? <Check size={14} aria-hidden="true" /> : <Circle size={12} aria-hidden="true" />}
                                                        <span className={styles.visuallyHidden}>{met ? "Atendido: " : "Pendente: "}</span>
                                                        {label}
                                                    </li>
                                                ))}
                                            </ul>
                                        )}
                                    </div>
                                </div>
                            )}

                            <div className={styles.label}>
                                <label htmlFor="admin-user-role">Cargo de acesso</label>
                                <Select id="admin-user-role" name="role" value={userForm.role}
                                    onChange={event => updateUserField("role", event.target.value)}
                                    aria-invalid={Boolean(userFieldErrors.role)}
                                    aria-describedby={userFieldErrors.role ? "new-user-role-error" : undefined}>
                                    {!access && <option value={userForm.role}>
                                        {userForm.role === "User" ? "Leitor" : userForm.role}
                                    </option>}
                                    {access?.roles.map(role => <option key={role.id} value={role.nome}>
                                        {role.nome === "User" ? "Leitor" : role.nome}
                                    </option>)}
                                </Select>
                                <UserFieldError id="new-user-role-error" message={userFieldErrors.role} />
                            </div>

                            <Checkbox checked={userForm.manager} onChange={event => {
                                const manager = event.target.checked;
                                setUserForm(current => ({ ...current, manager }));
                            }}>Gerente da empresa</Checkbox>
                            <p className={styles.hint}>Permite aprovar GMUDs emergenciais conforme as regras do fluxo.</p>

                            <div
                                className={styles.departmentSelector}
                                role="group"
                                aria-labelledby="user-departments-label"
                                aria-invalid={Boolean(userFieldErrors.departmentIds)}
                                aria-describedby={userFieldErrors.departmentIds ? "new-user-departments-error" : undefined}
                            >
                                <span id="user-departments-label" className={styles.label}>
                                    Departamentos
                                </span>

                                <div className={styles.checkboxGrid}>
                                    {departments.map(department => <Checkbox key={department.id} name="departmentIds"
                                        checked={userForm.departmentIds.includes(department.id)}
                                        onChange={() => toggleDepartment(department.id)}>{department.name}</Checkbox>)}
                                    {loadingDepartments && <p role="status">Carregando departamentos…</p>}
                                    {!loadingDepartments && !departmentLoadError && departments.length === 0 &&
                                        <p className={styles.hint}>Nenhum departamento disponível.</p>}

                                </div>
                                {!loadingDepartments && departmentLoadError && <Callout tone="danger" role="alert" title={departmentLoadError}>
                                    <Button onClick={retryDepartments}>Tentar novamente</Button>
                                </Callout>}
                                <UserFieldError id="new-user-departments-error" message={userFieldErrors.departmentIds} />
                            </div>

                        </fieldset>
                        {userError && <Callout tone="danger" title={userError} role="alert" />}
                        <div className={styles.modalFooter}>
                            <Dialog.Close render={<Button disabled={savingUser} />}>Cancelar</Dialog.Close>
                            <Button type="submit" variant="primary" loading={savingUser} disabled={!userForm.id && !passwordPolicy}>
                                {savingUser ? "Salvando…" : userForm.id ? "Salvar alterações" : "Criar usuário"}
                            </Button>
                        </div>
                        </form>
                    </Dialog.Popup>
                </Dialog.Portal>
            </Dialog.Root>

            <Dialog.Root open={departmentModalOpen} onOpenChange={open => { if (!savingDepartment) setDepartmentModalOpen(open); }}>
                <Dialog.Portal container={portal}>
                    <Dialog.Backdrop className={styles.backdrop} />
                    <Dialog.Popup className={styles.dialog} finalFocus={() => acionador.current?.isConnected ? acionador.current : titulo.current}>
                        <Dialog.Title>{departmentForm.id ? "Editar departamento" : "Novo departamento"}</Dialog.Title>
                        <form className={styles.form} onSubmit={event => {
                            event.preventDefault();
                            void handleSaveDepartment();
                        }}>
                            <Field label="Nome" required>{props => <Input {...props} value={departmentForm.name}
                                disabled={savingDepartment} onChange={event => setDepartmentForm({ ...departmentForm, name: event.target.value })} />}</Field>
                            {departmentError && <Callout tone="danger" title={departmentError} role="alert" />}
                            <div className={styles.modalFooter}>
                                <Dialog.Close render={<Button disabled={savingDepartment} />}>Cancelar</Dialog.Close>
                                <Button variant="primary" type="submit" loading={savingDepartment}>
                                    {savingDepartment ? "Salvando…" : departmentForm.id ? "Salvar alterações" : "Criar departamento"}
                                </Button>
                            </div>
                        </form>
                    </Dialog.Popup>
                </Dialog.Portal>
            </Dialog.Root>
        </div>
    );
}
