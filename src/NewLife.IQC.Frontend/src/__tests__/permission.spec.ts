import { describe, expect, it } from 'vitest';
import {
  ADMIN_ROLES,
  PERMISSION_ROLES,
  resolvePermission,
  roleHasPermission,
  type IqcPermissionName,
} from '../utils/permission';

/**
 * 业务权限点的前端判定。
 *
 * 这些断言守的是两条容易悄悄坏掉的约定：
 *   1. 未解析时按角色名回退，规则必须与后端 IqcAccessPolicy 一致；
 *   2. 已解析时严格按 Cube 授权，角色名不得再"兜底通过"。
 */
describe('业务权限判定', () => {
  describe('按角色名回退（Cube 授权未就绪）', () => {
    it('管理员不受映射表限制', () => {
      for (const role of ADMIN_ROLES) {
        expect(roleHasPermission([role], 'SystemAdmin')).toBe(true);
        expect(roleHasPermission([role], 'DeleteOrder')).toBe(true);
      }
    });

    it('检验员能录入提交，但不能审核、不能删单、不能登记整改', () => {
      expect(roleHasPermission(['检验员'], 'SubmitOrder')).toBe(true);
      expect(roleHasPermission(['检验员'], 'ReviewDisposition')).toBe(false);
      expect(roleHasPermission(['检验员'], 'DeleteOrder')).toBe(false);
      expect(roleHasPermission(['检验员'], 'ManageRectification')).toBe(false);
    });

    it('主管与 QE 分工：都能审核与整改，只有主管/经理能删单', () => {
      expect(roleHasPermission(['主管'], 'ReviewDisposition')).toBe(true);
      expect(roleHasPermission(['QE'], 'ReviewDisposition')).toBe(true);
      expect(roleHasPermission(['主管'], 'DeleteOrder')).toBe(true);
      expect(roleHasPermission(['QE'], 'DeleteOrder')).toBe(false);
    });

    it('供应商只能看供应商报告', () => {
      expect(roleHasPermission(['供应商'], 'ViewSupplierReport')).toBe(true);
      expect(roleHasPermission(['供应商'], 'ViewReport')).toBe(false);
    });

    it('角色名大小写与空白不影响判断', () => {
      expect(roleHasPermission(['  Inspector '], 'EnterResult')).toBe(true);
      expect(roleHasPermission(['MANAGER'], 'DeleteOrder')).toBe(true);
    });

    it('无角色或空输入一律拒绝', () => {
      expect(roleHasPermission([], 'CreateOrder')).toBe(false);
      expect(roleHasPermission(null, 'CreateOrder')).toBe(false);
      expect(roleHasPermission(undefined, 'CreateOrder')).toBe(false);
    });
  });

  describe('按 Cube 授权（已解析）', () => {
    it('授权集合里有才算，角色名不再兜底', () => {
      const options = {
        roles: ['管理员'],
        permissions: new Set<string>(['ReviewDisposition']),
        resolved: true,
      };
      expect(resolvePermission('ReviewDisposition', options)).toBe(true);
      expect(resolvePermission('DeleteOrder', options)).toBe(false);
    });

    it('权限集合为空即全拒绝（不能因为角色是管理员就放行）', () => {
      expect(
        resolvePermission('DeleteOrder', { roles: ['管理员'], permissions: new Set<string>(), resolved: true }),
      ).toBe(false);
      expect(resolvePermission('DeleteOrder', { roles: ['管理员'], permissions: null, resolved: true })).toBe(false);
    });

    it('接受数组形式的权限列表', () => {
      expect(
        resolvePermission('ManageRectification', {
          roles: [],
          permissions: ['ManageRectification'],
          resolved: true,
        }),
      ).toBe(true);
    });

    it('未解析时忽略权限集合，走角色名', () => {
      expect(
        resolvePermission('ReviewDisposition', {
          roles: ['检验员'],
          permissions: new Set<string>(['ReviewDisposition']),
          resolved: false,
        }),
      ).toBe(false);
    });
  });

  it('映射表覆盖全部权限点，避免新增权限点后静默判成无权', () => {
    const keys = Object.keys(PERMISSION_ROLES) as IqcPermissionName[];
    expect(keys).toHaveLength(11);
    expect(keys).toContain('DeleteOrder');
    expect(keys).toContain('ManageRectification');
    for (const key of keys) expect(Array.isArray(PERMISSION_ROLES[key])).toBe(true);
  });
});
