import { Link, Navigate } from "react-router";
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
    useState,
} from "react";

import {
    Building2,
    Check,
    ChevronLeft,
    ChevronRight,
    Circle,
    Eye,
    EyeOff,
    Pencil,
    Plus,
    Search,
    Trash2,
    UserCheck,
    UserPlus,
    Users,
    UserX,
    X,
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
    | "communication";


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
    const [identityOpen, setIdentityOpen] = useState(false);
    const [access, setAccess] = useState<Awaited<ReturnType<typeof listRoles>>>();
    const [accessError, setAccessError] = useState(false);
    const [accessAttempt, setAccessAttempt] = useState(0);

    useEffect(() => {
        const request = new AbortController();
        void listRoles(request.signal).then(setAccess).catch(() => {
            if (!request.signal.aborted) setAccessError(true);
        });
        return () => request.abort();
    }, [accessAttempt]);
    const [userFieldErrors, setUserFieldErrors] = useState<CreateUserFieldErrors>({});
    const [passwordVisible, setPasswordVisible] = useState(false);
    const [passwordPolicy, setPasswordPolicy] = useState<PasswordPolicy | null>();
    const [passwordPolicyAttempt, setPasswordPolicyAttempt] = useState(0);
    const [
        activeTab,
        setActiveTab,
    ] = useState<AdminTab>(
        "users"
    );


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


    const [search, setSearch] =
        useState("");


    const [page, setPage] =
        useState(1);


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
        async function loadDepartments() {
            setLoadingDepartments(true);

            try {
                const data =
                    await getDepartments();

                setDepartments(
                    data ?? []
                );
            } finally {
                setLoadingDepartments(
                    false
                );
            }
        }

        loadDepartments();
    }, []);


    const loadUsers = useCallback(async (
        targetPage: number,
        targetSearch: string
    ) => {
        setLoadingUsers(true);

        try {
            const result =
                await getUsers(
                    targetPage,
                    targetSearch
                );

            setUsers(
                result.items
            );

            setTotalPages(
                result.totalPages
            );

            setTotalItems(
                result.totalItems
            );

            setUserError("");
        } catch (error) {
            console.error(
                "Erro ao carregar usuários:",
                error
            );

            setUsers([]);

            setUserError(
                "Não foi possível carregar os usuários."
            );
        } finally {
            setLoadingUsers(false);
        }
    }, []);


    useEffect(() => {
        if (
            activeTab !==
            "users"
        ) {
            return;
        }

        const timeout =
            window.setTimeout(
                () => {
                    loadUsers(
                        page,
                        search
                    );
                },
                300
            );

        return () => {
            window.clearTimeout(
                timeout
            );
        };
    }, [
        activeTab,
        loadUsers,
        page,
        search,
    ]);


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


    function handleSearchChange(
        value: string
    ) {
        setSearch(value);

        if (
            activeTab ===
            "users"
        ) {
            setPage(1);
        }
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
                await loadUsers(
                    page,
                    search
                );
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
                setPage(1);

                await loadUsers(
                    1,
                    search
                );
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
                if (userForm.id) setUserError(message);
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

        const confirmed =
            window.confirm(
                `Deseja ${action} o usuário "${user.name}"?`
            );

        if (!confirmed) {
            return;
        }

        try {
            await updateUserStatus(
                user.id,
                !user.active
            );
            notify({
                type: "success",
                message: user.active ? "Usuário desativado com sucesso." : "Usuário ativado com sucesso.",
            });

            await loadUsers(
                page,
                search
            );
        } catch (error) {
            const message = getOperationError(error, `Não foi possível ${action} o usuário.`);
            if (message) notify({ type: "error", message });
        }
    }


    function openCreateDepartment() {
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
        const confirmed =
            window.confirm(
                `Deseja excluir o departamento "${department.name}"?`
            );


        if (!confirmed) {
            return;
        }


        try {
            await deleteDepartment(
                department.id
            );


            notify({ type: "success", message: "Departamento excluído com sucesso." });
            await refreshDepartments();
        } catch (error) {
            const message = getOperationError(error, "Não foi possível excluir o departamento.");
            if (message) notify({ type: "error", message });
        }
    }


    if (identityOpen) {
        return (
            <div className={styles.page}>
                <header className={styles.header}><h1>Identidade e acesso</h1></header>
                <button className={styles.secondaryButton} type="button" onClick={() => setIdentityOpen(false)}>
                    Voltar à administração
                </button>
                {accessError && <p role="alert">Não foi possível carregar as roles.
                    <button type="button" onClick={() => {
                        setAccessError(false);
                        setAccessAttempt(value => value + 1);
                    }}>Tentar novamente</button></p>}
                {access ? <RoleManagement {...access} onChange={setAccess} /> : !accessError && <p role="status">Carregando roles…</p>}
            </div>
        );
    }

    return (
        <div className={styles.page}>
            <header
                className={
                    styles.header
                }
            >
                <div>
                    <h1>
                        Administração
                    </h1>

                    <p>
                        Gerencie usuários,
                        permissões e departamentos
                        do RapidWiki.
                    </p>
                </div>
            </header>


            <div
                className={
                    styles.tabs
                }
            >
                <button
                    type="button"
                    data-active={
                        activeTab ===
                        "users"
                    }
                    onClick={() => {
                        setActiveTab(
                            "users"
                        );

                        setSearch("");

                        setPage(1);
                    }}
                >
                    <Users size={16} />

                    Usuários
                </button>


                <button
                    type="button"
                    data-active={
                        activeTab ===
                        "departments"
                    }
                    onClick={() => {
                        setActiveTab(
                            "departments"
                        );

                        setSearch("");
                    }}
                >
                    <Building2
                        size={16}
                    />

                    Departamentos
                </button>
                <button type="button" onClick={() => setIdentityOpen(true)}>Identidade e acesso</button>
                {hasRole("Admin") && <Link to="/admin/saude-api">Saúde da API</Link>}
                {(can("administracao.gerenciar-ambientes-gmud") || can("administracao.gerenciar-impactos-gmud")) &&
                    <Link to="/admin/gmud">GMUD</Link>}
                {canManageNoticeCategories && (
                    <button type="button" data-active={activeTab === "communication"}
                        aria-pressed={activeTab === "communication"}
                        onClick={() => setActiveTab("communication")}>
                        Comunicação
                    </button>
                )}
            </div>


            {activeTab === "communication" && canManageNoticeCategories && <NoticeCategories />}

            <div hidden={activeTab === "communication" && canManageNoticeCategories}>
            <div
                className={
                    styles.toolbar
                }
            >
                <div
                    className={
                        styles.search
                    }
                >
                    <Search size={15} />

                    <input
                        value={search}
                        onChange={(
                            event
                        ) =>
                            handleSearchChange(
                                event.target.value
                            )
                        }
                        placeholder={
                            activeTab ===
                            "users"
                                ? "Buscar usuário por nome..."
                                : "Buscar departamento..."
                        }
                    />
                </div>


                {activeTab ===
                "users" ? (
                    <button
                        className={
                            styles.primaryButton
                        }
                        type="button"
                        onClick={
                            openCreateUser
                        }
                    >
                        <UserPlus
                            size={15}
                        />

                        Novo usuário
                    </button>
                ) : (
                    <button
                        className={
                            styles.primaryButton
                        }
                        type="button"
                        onClick={
                            openCreateDepartment
                        }
                    >
                        <Plus size={15} />

                        Novo departamento
                    </button>
                )}
            </div>


            {activeTab ===
            "users" ? (
                <>
                    <section
                        className={
                            styles.panel
                        }
                    >
                        <div
                            className={
                                styles.tableHeader
                            }
                        >
                            <span>
                                Usuário
                            </span>

                            <span>
                                Permissão
                            </span>

                            <span>
                                Departamentos
                            </span>

                            <span />
                        </div>


                        {loadingUsers ? (
                            <div
                                className={
                                    styles.panelMessage
                                }
                            >
                                Carregando usuários...
                            </div>
                        ) : users.length >
                          0 ? (
                            users.map(
                                (user) => (
                                    <div
                                        key={
                                            user.id
                                        }
                                        className={
                                            styles.tableRow
                                        }
                                    >
                                        <div
                                            className={
                                                styles.userInfo
                                            }
                                        >
                                            <div
                                                className={
                                                    styles.avatar
                                                }
                                            >
                                                {user.name
                                                    .charAt(
                                                        0
                                                    )
                                                    .toUpperCase()}
                                            </div>

                                            <div>
                                                <strong>
                                                    {
                                                        user.name
                                                    }
                                                </strong>

                                                <span>
                                                    {
                                                        user.email
                                                    }
                                                </span>
                                            </div>
                                        </div>


                                        <span
                                            className={
                                                styles.role
                                            }
                                        >
                                            {
                                                user.role
                                            }
                                            {user.manager && " · Validador de GMUD"}
                                        </span>


                                        <div
                                            className={
                                                styles.departments
                                            }
                                        >
                                            {user
                                                .departments
                                                .length >
                                            0 ? (
                                                user.departments.map(
                                                    (
                                                        department
                                                    ) => (
                                                        <span
                                                            key={
                                                                department.id
                                                            }
                                                        >
                                                            {
                                                                department.name
                                                            }
                                                        </span>
                                                    )
                                                )
                                            ) : (
                                                <span
                                                    className={
                                                        styles.empty
                                                    }
                                                >
                                                    Nenhum
                                                </span>
                                            )}
                                        </div>


                                        <div
                                            className={
                                                styles.actions
                                            }
                                        >
                                            <button
                                                type="button"
                                                title="Editar usuário"
                                                onClick={() =>
                                                    openEditUser(
                                                        user
                                                    )
                                                }
                                            >
                                                <Pencil
                                                    size={
                                                        14
                                                    }
                                                />
                                            </button>

                                            <button
                                                type="button"
                                                title={
                                                    user.active
                                                        ? "Desativar usuário"
                                                        : "Ativar usuário"
                                                }
                                                onClick={() =>
                                                    handleUpdateUserStatus(
                                                        user
                                                    )
                                                }
                                            >
                                                {user.active ? (
                                                    <UserX
                                                        size={
                                                            14
                                                        }
                                                    />
                                                ) : (
                                                    <UserCheck
                                                        size={
                                                            14
                                                        }
                                                    />
                                                )}
                                            </button>
                                        </div>
                                    </div>
                                )
                            )
                        ) : (
                            <div
                                className={
                                    styles.panelMessage
                                }
                            >
                                Nenhum usuário encontrado.
                            </div>
                        )}
                    </section>


                    {!loadingUsers &&
                        totalItems >
                            0 && (
                            <div
                                className={
                                    styles.pagination
                                }
                            >
                                <button
                                    type="button"
                                    disabled={
                                        page <=
                                        1
                                    }
                                    onClick={() =>
                                        setPage(
                                            (
                                                current
                                            ) =>
                                                current -
                                                1
                                        )
                                    }
                                >
                                    <ChevronLeft
                                        size={
                                            15
                                        }
                                    />

                                    Anterior
                                </button>

                                <span>
                                    Página{" "}
                                    {page} de{" "}
                                    {Math.max(
                                        totalPages,
                                        1
                                    )}
                                </span>

                                <button
                                    type="button"
                                    disabled={
                                        page >=
                                        totalPages
                                    }
                                    onClick={() =>
                                        setPage(
                                            (
                                                current
                                            ) =>
                                                current +
                                                1
                                        )
                                    }
                                >
                                    Próxima

                                    <ChevronRight
                                        size={
                                            15
                                        }
                                    />
                                </button>
                            </div>
                        )}
                </>
            ) : (
                <section
                    className={
                        styles.departmentGrid
                    }
                >
                    {loadingDepartments ? (
                        <div>
                            Carregando departamentos...
                        </div>
                    ) : (
                        filteredDepartments.map(
                            (
                                department
                            ) => (
                                <article
                                    key={
                                        department.id
                                    }
                                    className={
                                        styles.departmentCard
                                    }
                                >
                                    <div
                                        className={
                                            styles.departmentIcon
                                        }
                                    >
                                        <Building2
                                            size={
                                                18
                                            }
                                        />
                                    </div>

                                    <div
                                        className={
                                            styles.departmentContent
                                        }
                                    >
                                        <strong>
                                            {
                                                department.name
                                            }
                                        </strong>

                                        <span>
                                            Departamento
                                        </span>
                                    </div>

                                    <div
                                        className={
                                            styles.actions
                                        }
                                    >
                                        <button
                                            type="button"
                                            onClick={() =>
                                                openEditDepartment(
                                                    department
                                                )
                                            }
                                        >
                                            <Pencil
                                                size={
                                                    14
                                                }
                                            />
                                        </button>

                                        <button
                                            type="button"
                                            onClick={() =>
                                                handleDeleteDepartment(
                                                    department
                                                )
                                            }
                                        >
                                            <Trash2
                                                size={
                                                    14
                                                }
                                            />
                                        </button>
                                    </div>
                                </article>
                            )
                        )
                    )}
                </section>
            )}


            {userModalOpen && (
                <div
                    className={
                        styles.modalBackdrop
                    }
                    onMouseDown={() => {
                        if (
                            !savingUser
                        ) {
                            setUserModalOpen(
                                false
                            );
                        }
                    }}
                >
                    <form
                        className={styles.modal}
                        noValidate
                        onSubmit={(event) => {
                            event.preventDefault();
                            void handleSaveUser(event.currentTarget);
                        }}
                        onMouseDown={(
                            event
                        ) =>
                            event.stopPropagation()
                        }
                    >
                        <div
                            className={
                                styles.modalHeader
                            }
                        >
                            <div>
                                <h2>
                                    {userForm.id
                                        ? "Editar usuário"
                                        : "Novo usuário"}
                                </h2>

                                <p>
                                    Configure os
                                    dados, permissão
                                    e departamentos
                                    do usuário.
                                </p>
                            </div>

                            <button
                                type="button"
                                disabled={
                                    savingUser
                                }
                                onClick={() =>
                                    setUserModalOpen(
                                        false
                                    )
                                }
                            >
                                <X
                                    size={
                                        18
                                    }
                                />
                            </button>
                        </div>


                        <div
                            className={
                                styles.form
                            }
                        >
                            <div className={styles.label}>
                                <label htmlFor="admin-user-name">Nome</label>
                                <input id="admin-user-name" name="name" autoComplete="off" required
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
                                <input id="admin-user-email" name="email" type="email" autoComplete="off" required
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
                                <input id="admin-user-phone" name="phone" type="tel" autoComplete="off"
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
                                        <input id="new-user-password" name="password"
                                            type={passwordVisible ? "text" : "password"} autoComplete="new-password" required
                                            value={userForm.password}
                                            onChange={event => updateUserField("password", event.target.value)}
                                            placeholder="Senha inicial"
                                            aria-invalid={Boolean(userFieldErrors.password)}
                                            aria-describedby={userFieldErrors.password
                                                ? "new-user-password-error new-user-password-requirements"
                                                : "new-user-password-requirements"}
                                        />
                                        <button type="button" className={styles.passwordToggle}
                                            onClick={() => setPasswordVisible(visible => !visible)}
                                            aria-label={passwordVisible ? "Ocultar senha" : "Mostrar senha"}
                                            aria-controls="new-user-password">
                                            {passwordVisible ? <EyeOff size={17} aria-hidden="true" /> : <Eye size={17} aria-hidden="true" />}
                                        </button>
                                    </div>
                                    <UserFieldError id="new-user-password-error" message={userFieldErrors.password} />
                                    <div className={styles.passwordRequirements} id="new-user-password-requirements">
                                        {passwordPolicy === undefined && <span role="status">Carregando requisitos da senha…</span>}
                                        {passwordPolicy === null && (
                                            <div>
                                                Não foi possível carregar os requisitos da senha.{" "}
                                                <button type="button" className={styles.retryPolicy} onClick={() => {
                                                    setPasswordPolicy(undefined);
                                                    setPasswordPolicyAttempt(attempt => attempt + 1);
                                                }}>Tentar novamente</button>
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
                                <label htmlFor="admin-user-role">Permissão</label>
                                <select id="admin-user-role" name="role" value={userForm.role}
                                    onChange={event => updateUserField("role", event.target.value)}
                                    aria-invalid={Boolean(userFieldErrors.role)}
                                    aria-describedby={userFieldErrors.role ? "new-user-role-error" : undefined}>
                                    {!access && <option value={userForm.role}>
                                        {userForm.role === "User" ? "Leitor" : userForm.role}
                                    </option>}
                                    {access?.roles.map(role => <option key={role.id} value={role.nome}>
                                        {role.nome === "User" ? "Leitor" : role.nome}
                                    </option>)}
                                </select>
                                <UserFieldError id="new-user-role-error" message={userFieldErrors.role} />
                            </div>

                            {/* Fora de .form > label, que empilha rótulo e campo. */}
                            <div>
                                <label className={styles.checkbox}>
                                    <input
                                        type="checkbox"
                                        checked={userForm.manager}
                                        onChange={(event) =>
                                            setUserForm((current) => ({
                                                ...current,
                                                manager: event.target.checked,
                                            }))
                                        }
                                    />

                                    <span>
                                        Validador de GMUD
                                    </span>
                                </label>
                            </div>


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

                                <div
                                    className={
                                        styles.checkboxGrid
                                    }
                                >
                                    {departments.map(
                                        (
                                            department
                                        ) => (
                                            <label
                                                key={
                                                    department.id
                                                }
                                                className={
                                                    styles.checkbox
                                                }
                                            >
                                                <input
                                                    type="checkbox"
                                                    checked={userForm.departmentIds.includes(
                                                        department.id
                                                    )}
                                                    onChange={() =>
                                                        toggleDepartment(
                                                            department.id
                                                        )
                                                    }
                                                />

                                                <span>
                                                    {
                                                        department.name
                                                    }
                                                </span>
                                            </label>
                                        )
                                    )}
                                </div>
                                <UserFieldError id="new-user-departments-error" message={userFieldErrors.departmentIds} />
                            </div>

                            {userForm.id && userError && (
                                <div
                                    className={
                                        styles.error
                                    }
                                >
                                    {
                                        userError
                                    }
                                </div>
                            )}
                        </div>


                        <div
                            className={
                                styles.modalFooter
                            }
                        >
                            <button
                                type="button"
                                className={
                                    styles.secondaryButton
                                }
                                disabled={
                                    savingUser
                                }
                                onClick={() =>
                                    setUserModalOpen(
                                        false
                                    )
                                }
                            >
                                Cancelar
                            </button>

                            <button
                                type="submit"
                                className={styles.primaryButton}
                                disabled={savingUser || (!userForm.id && !passwordPolicy)}
                            >
                                {savingUser
                                    ? "Salvando..."
                                    : userForm.id
                                      ? "Salvar alterações"
                                      : "Criar usuário"}
                            </button>
                        </div>
                    </form>
                </div>
            )}


            {departmentModalOpen && (
                <div
                    className={
                        styles.modalBackdrop
                    }
                    onMouseDown={() => {
                        if (
                            !savingDepartment
                        ) {
                            setDepartmentModalOpen(
                                false
                            );
                        }
                    }}
                >
                    <div
                        className={
                            styles.modalSmall
                        }
                        onMouseDown={(
                            event
                        ) =>
                            event.stopPropagation()
                        }
                    >
                        <div
                            className={
                                styles.modalHeader
                            }
                        >
                            <div>
                                <h2>
                                    {departmentForm.id
                                        ? "Editar departamento"
                                        : "Novo departamento"}
                                </h2>
                            </div>

                            <button
                                type="button"
                                disabled={
                                    savingDepartment
                                }
                                onClick={() =>
                                    setDepartmentModalOpen(
                                        false
                                    )
                                }
                            >
                                <X
                                    size={
                                        18
                                    }
                                />
                            </button>
                        </div>


                        <div
                            className={
                                styles.form
                            }
                        >
                            <label>
                                Nome

                                <input
                                    value={
                                        departmentForm.name
                                    }
                                    disabled={
                                        savingDepartment
                                    }
                                    onChange={(
                                        event
                                    ) =>
                                        setDepartmentForm(
                                            (
                                                current
                                            ) => ({
                                                ...current,

                                                name:
                                                    event
                                                        .target
                                                        .value,
                                            })
                                        )
                                    }
                                    placeholder="Ex: Suporte"
                                />
                            </label>


                            {departmentError && (
                                <div
                                    className={
                                        styles.error
                                    }
                                >
                                    {
                                        departmentError
                                    }
                                </div>
                            )}
                        </div>


                        <div
                            className={
                                styles.modalFooter
                            }
                        >
                            <button
                                type="button"
                                className={
                                    styles.secondaryButton
                                }
                                disabled={
                                    savingDepartment
                                }
                                onClick={() =>
                                    setDepartmentModalOpen(
                                        false
                                    )
                                }
                            >
                                Cancelar
                            </button>

                            <button
                                type="button"
                                className={
                                    styles.primaryButton
                                }
                                disabled={
                                    savingDepartment
                                }
                                onClick={
                                    handleSaveDepartment
                                }
                            >
                                {savingDepartment
                                    ? "Salvando..."
                                    : departmentForm.id
                                      ? "Salvar alterações"
                                      : "Criar departamento"}
                            </button>
                        </div>
                    </div>
                </div>
            )}
            </div>
        </div>
    );
}
